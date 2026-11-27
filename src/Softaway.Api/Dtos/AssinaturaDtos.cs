namespace Softaway.Api.Dtos;

public sealed record AssinaturaPedido(string Cnpj, string Nome, string EnderecoApi, DateTime? ValidaAte, bool Ativa = true);

public sealed record AssinaturaResposta(string Cnpj, string Nome, string EnderecoApi);
