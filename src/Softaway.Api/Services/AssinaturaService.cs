using Microsoft.EntityFrameworkCore;
using Softaway.Api.Dtos;
using Softaway.Api.Persistence;

namespace Softaway.Api.Services;

public sealed class AssinaturaService
{
    private readonly SoftawayDbContext _db;

    public AssinaturaService(SoftawayDbContext db) => _db = db;

    public async Task<AssinaturaResposta?> ConsultarAsync(string cnpj, CancellationToken cancellationToken)
    {
        var digitos = Normalizar(cnpj);
        if (digitos is null || !Valido(digitos))
            return null;

        var assinatura = await _db.Assinaturas.FirstOrDefaultAsync(item => item.Cnpj == digitos, cancellationToken);
        if (assinatura is null || !assinatura.Ativa)
            return null;
        if (assinatura.ValidaAte is DateTime limite && limite < DateTime.UtcNow)
            return null;

        return new AssinaturaResposta(assinatura.Cnpj, assinatura.Nome, assinatura.EnderecoApi);
    }

    public async Task<(AssinaturaResposta? Resposta, string? Erro)> GravarAsync(
        AssinaturaPedido pedido,
        CancellationToken cancellationToken)
    {
        var digitos = Normalizar(pedido.Cnpj);
        if (digitos is null || !Valido(digitos))
            return (null, "CNPJ inválido.");
        if (string.IsNullOrWhiteSpace(pedido.Nome))
            return (null, "Nome da empresa é obrigatório.");
        if (!Uri.TryCreate(pedido.EnderecoApi?.Trim(), UriKind.Absolute, out var endereco)
            || endereco.Scheme is not ("http" or "https"))
            return (null, "Endereço da API do cliente é obrigatório.");

        var atual = await _db.Assinaturas.FirstOrDefaultAsync(item => item.Cnpj == digitos, cancellationToken);
        if (atual is null)
        {
            atual = new Assinatura { Cnpj = digitos };
            _db.Assinaturas.Add(atual);
        }

        atual.Nome = pedido.Nome.Trim();
        atual.EnderecoApi = pedido.EnderecoApi.Trim().TrimEnd('/');
        atual.Ativa = pedido.Ativa;
        atual.ValidaAte = pedido.ValidaAte;
        await _db.SaveChangesAsync(cancellationToken);
        return (new AssinaturaResposta(atual.Cnpj, atual.Nome, atual.EnderecoApi), null);
    }

    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var digitos = new string(texto.Where(char.IsDigit).ToArray());
        return digitos.Length == 14 ? digitos : null;
    }

    public static bool Valido(string digitos)
    {
        if (digitos.Length != 14 || digitos.All(c => c == digitos[0]))
            return false;

        return Digito(digitos, 12) == digitos[12] - '0'
            && Digito(digitos, 13) == digitos[13] - '0';
    }

    private static int Digito(string digitos, int tamanho)
    {
        var soma = 0;
        var peso = tamanho - 7;
        for (var i = 0; i < tamanho; i++)
        {
            soma += (digitos[i] - '0') * peso;
            peso = peso == 2 ? 9 : peso - 1;
        }

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
