using System.IO;
using System.Text.Json;

namespace AcaiPos.Desktop.Sync;

/// <summary>
/// Guarda as cotações que este caixa assumiu e ainda não vendeu, mais o que falta avisar ao hub.
/// </summary>
public sealed class FilaOrcamentoCaixa
{
    private readonly string _arquivo;
    private readonly object _gate = new();
    private Estado _estado;

    public FilaOrcamentoCaixa()
    {
        var pasta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AcaiPos");
        Directory.CreateDirectory(pasta);
        _arquivo = Path.Combine(pasta, "orcamentos-caixa.json");
        _estado = Ler();
    }

    public void AnotarAssumido(Guid id)
    {
        lock (_gate)
        {
            if (!_estado.Assumidos.Contains(id))
                _estado.Assumidos.Add(id);
            _estado.Liberar.Remove(id);
            Salvar();
        }
    }

    public IReadOnlyList<Guid> PrepararEfetivacao()
    {
        lock (_gate)
        {
            var ids = _estado.Assumidos.ToList();
            _estado.Assumidos.Clear();
            foreach (var id in ids)
            {
                if (!_estado.Efetivar.Contains(id))
                    _estado.Efetivar.Add(id);
                _estado.Liberar.Remove(id);
            }

            Salvar();
            return ids;
        }
    }

    public void DevolverAssumidos(IReadOnlyList<Guid> ids)
    {
        lock (_gate)
        {
            foreach (var id in ids)
            {
                _estado.Efetivar.Remove(id);
                if (!_estado.Assumidos.Contains(id))
                    _estado.Assumidos.Add(id);
            }

            Salvar();
        }
    }

    public void PrepararLiberacao()
    {
        lock (_gate)
        {
            foreach (var id in _estado.Assumidos)
            {
                if (!_estado.Efetivar.Contains(id) && !_estado.Liberar.Contains(id))
                    _estado.Liberar.Add(id);
            }

            _estado.Assumidos.Clear();
            Salvar();
        }
    }

    public async Task ProcessarAsync(OrcamentosHub hub, string endereco, CancellationToken cancellationToken = default)
    {
        List<Guid> efetivar;
        List<Guid> liberar;
        lock (_gate)
        {
            efetivar = _estado.Efetivar.ToList();
            liberar = _estado.Liberar.ToList();
        }

        foreach (var id in efetivar)
        {
            if (await ConcluirAsync(() => hub.EfetivarAsync(endereco, id, cancellationToken), efetivado: true))
                Remover(id, efetivar: true);
        }

        foreach (var id in liberar)
        {
            if (await ConcluirAsync(() => hub.LiberarAsync(endereco, id, cancellationToken), efetivado: false))
                Remover(id, efetivar: false);
        }
    }

    private async Task<bool> ConcluirAsync(Func<Task> acao, bool efetivado)
    {
        try
        {
            await acao();
            return true;
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("não encontrado", StringComparison.OrdinalIgnoreCase))
                return true;
            if (ex.Message.Contains("já foi efetivado", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!efetivado && ex.Message.Contains("não está assumido", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void Remover(Guid id, bool efetivar)
    {
        lock (_gate)
        {
            if (efetivar)
                _estado.Efetivar.Remove(id);
            else
                _estado.Liberar.Remove(id);
            Salvar();
        }
    }

    private Estado Ler()
    {
        try
        {
            if (!File.Exists(_arquivo))
                return new Estado();

            return JsonSerializer.Deserialize<Estado>(File.ReadAllText(_arquivo)) ?? new Estado();
        }
        catch (Exception)
        {
            return new Estado();
        }
    }

    private void Salvar()
    {
        File.WriteAllText(_arquivo, JsonSerializer.Serialize(_estado));
    }

    private sealed class Estado
    {
        public List<Guid> Assumidos { get; set; } = [];
        public List<Guid> Efetivar { get; set; } = [];
        public List<Guid> Liberar { get; set; } = [];
    }
}
