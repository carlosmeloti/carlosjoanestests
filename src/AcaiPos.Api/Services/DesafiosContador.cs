using System.Collections.Concurrent;

namespace AcaiPos.Api.Services;

public sealed class DesafiosContador
{
    private readonly ConcurrentDictionary<string, (string Cnpj, DateTime ExpiraEm)> _pendentes = new();

    public string Emitir(string cnpj)
    {
        var agora = DateTime.UtcNow;
        foreach (var item in _pendentes)
        {
            if (item.Value.ExpiraEm <= agora)
                _pendentes.TryRemove(item.Key, out _);
        }

        var nonce = Guid.NewGuid().ToString("N");
        _pendentes[nonce] = (cnpj, agora.AddMinutes(2));
        return nonce;
    }

    public bool Consumir(string nonce, string cnpj)
    {
        if (!_pendentes.TryRemove(nonce, out var pendente))
            return false;

        return pendente.Cnpj == cnpj && pendente.ExpiraEm > DateTime.UtcNow;
    }
}
