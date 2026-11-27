using System.Text.Json;

namespace AcaiPos.Contador.Services;

public sealed class EmpresaLocal
{
    public string Cnpj { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string EnderecoApi { get; set; } = string.Empty;
    public string PfxProtegido { get; set; } = string.Empty;
    public string SenhaProtegida { get; set; } = string.Empty;

    public override string ToString() => string.IsNullOrWhiteSpace(Nome) ? Cnpj : Nome;
}

public sealed class InscricoesLocais
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _arquivo;

    public InscricoesLocais(string pasta)
    {
        Directory.CreateDirectory(pasta);
        _arquivo = Path.Combine(pasta, "inscricoes.json");
        EnderecoSoftaway = Ler().EnderecoSoftaway;
    }

    public string EnderecoSoftaway { get; private set; } = string.Empty;

    public IReadOnlyList<EmpresaLocal> Empresas => Ler().Empresas;

    public void GuardarEndereco(string endereco)
    {
        var cadastro = Ler();
        cadastro.EnderecoSoftaway = endereco.Trim().TrimEnd('/');
        EnderecoSoftaway = cadastro.EnderecoSoftaway;
        Gravar(cadastro);
    }

    public EmpresaLocal Guardar(EmpresaLocal empresa)
    {
        var cadastro = Ler();
        var existente = cadastro.Empresas.FindIndex(item => item.Cnpj == empresa.Cnpj);
        if (existente >= 0)
            cadastro.Empresas[existente] = empresa;
        else
            cadastro.Empresas.Add(empresa);
        Gravar(cadastro);
        return empresa;
    }

    public void AtualizarEndereco(string cnpj, string enderecoApi)
    {
        var cadastro = Ler();
        var empresa = cadastro.Empresas.FirstOrDefault(item => item.Cnpj == cnpj);
        if (empresa is null)
            return;

        empresa.EnderecoApi = enderecoApi.Trim().TrimEnd('/');
        Gravar(cadastro);
    }

    private Cadastro Ler()
    {
        if (!File.Exists(_arquivo))
            return new Cadastro();

        var cadastro = JsonSerializer.Deserialize<Cadastro>(File.ReadAllText(_arquivo), Json) ?? new Cadastro();
        EnderecoSoftaway = cadastro.EnderecoSoftaway;
        return cadastro;
    }

    private void Gravar(Cadastro cadastro)
    {
        EnderecoSoftaway = cadastro.EnderecoSoftaway;
        File.WriteAllText(_arquivo, JsonSerializer.Serialize(cadastro, Json));
    }

    private sealed class Cadastro
    {
        public string EnderecoSoftaway { get; set; } = string.Empty;
        public List<EmpresaLocal> Empresas { get; set; } = [];
    }
}
