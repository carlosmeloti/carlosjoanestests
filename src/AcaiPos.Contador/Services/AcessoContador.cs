using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AcaiPos.Domain.Fiscal;

namespace AcaiPos.Contador.Services;

public sealed class AcessoContador
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly InscricoesLocais _inscricoes;

    public AcessoContador(InscricoesLocais inscricoes) => _inscricoes = inscricoes;

    public string? Token { get; private set; }
    public EmpresaLocal? Empresa { get; private set; }

    public async Task InscreverAsync(string enderecoSoftaway, string caminhoPfx, string senha, CancellationToken cancellationToken = default)
    {
        var pfx = await File.ReadAllBytesAsync(caminhoPfx, cancellationToken);
        using var certificado = Abrir(pfx, senha);
        var cnpj = CnpjDoCertificado(certificado);
        var assinatura = await ConsultarAsync(enderecoSoftaway, cnpj, cancellationToken);
        var token = await EntrarNaLojaAsync(assinatura.EnderecoApi, certificado, cnpj, cancellationToken);
        _inscricoes.GuardarEndereco(enderecoSoftaway);
        Empresa = _inscricoes.Guardar(new EmpresaLocal
        {
            Cnpj = cnpj,
            Nome = assinatura.Nome,
            EnderecoApi = assinatura.EnderecoApi.TrimEnd('/'),
            PfxProtegido = ProtecaoLocal.Proteger(pfx),
            SenhaProtegida = ProtecaoLocal.Proteger(senha)
        });
        Token = token;
    }

    public async Task EntrarAsync(EmpresaLocal empresa, CancellationToken cancellationToken = default)
    {
        using var certificado = Abrir(ProtecaoLocal.RevelarBytes(empresa.PfxProtegido), ProtecaoLocal.Revelar(empresa.SenhaProtegida));
        try
        {
            Token = await EntrarNaLojaAsync(empresa.EnderecoApi, certificado, empresa.Cnpj, cancellationToken);
            Empresa = empresa;
        }
        catch (InvalidOperationException) when (!string.IsNullOrWhiteSpace(_inscricoes.EnderecoSoftaway))
        {
            var assinatura = await ConsultarAsync(_inscricoes.EnderecoSoftaway, empresa.Cnpj, cancellationToken);
            _inscricoes.AtualizarEndereco(empresa.Cnpj, assinatura.EnderecoApi);
            empresa.EnderecoApi = assinatura.EnderecoApi.TrimEnd('/');
            Token = await EntrarNaLojaAsync(empresa.EnderecoApi, certificado, empresa.Cnpj, cancellationToken);
            Empresa = empresa;
        }
    }

    public async Task<IReadOnlyList<VendaRemota>> VendasAsync(DateTime desde, DateTime ate, CancellationToken cancellationToken = default)
    {
        var resposta = await EnviarAsync(HttpMethod.Get, $"/api/contador/vendas?desde={Uri.EscapeDataString(desde.ToString("o"))}&ate={Uri.EscapeDataString(ate.ToString("o"))}", null, cancellationToken);
        return await resposta.Content.ReadFromJsonAsync<List<VendaRemota>>(cancellationToken) ?? [];
    }

    public async Task<VendaDetalheRemota> DetalheAsync(Guid vendaId, CancellationToken cancellationToken = default)
    {
        var resposta = await EnviarAsync(HttpMethod.Get, $"/api/contador/vendas/{vendaId}", null, cancellationToken);
        return await resposta.Content.ReadFromJsonAsync<VendaDetalheRemota>(cancellationToken)
            ?? throw new InvalidOperationException("Venda sem detalhe.");
    }

    public Task<byte[]> XmlAsync(Guid vendaId, bool evento, CancellationToken cancellationToken = default)
        => BaixarAsync($"/api/contador/vendas/{vendaId}/{(evento ? "evento" : "xml")}", cancellationToken);

    public Task<byte[]> ZipAsync(DateTime desde, DateTime ate, CancellationToken cancellationToken = default)
        => BaixarAsync($"/api/contador/xml.zip?desde={Uri.EscapeDataString(desde.ToString("o"))}&ate={Uri.EscapeDataString(ate.ToString("o"))}", cancellationToken);

    private async Task<byte[]> BaixarAsync(string caminho, CancellationToken cancellationToken)
    {
        var resposta = await EnviarAsync(HttpMethod.Get, caminho, null, cancellationToken);
        return await resposta.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, HttpContent? corpo, CancellationToken cancellationToken)
    {
        if (Empresa is null || string.IsNullOrWhiteSpace(Token))
            throw new InvalidOperationException("Nenhuma empresa aberta.");

        using var pedido = new HttpRequestMessage(metodo, Empresa.EnderecoApi.TrimEnd('/') + caminho) { Content = corpo };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "A API do cliente recusou o acesso.", cancellationToken));
        return resposta;
    }

    private async Task<AssinaturaRemota> ConsultarAsync(string endereco, string cnpj, CancellationToken cancellationToken)
    {
        var baseUrl = endereco.Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException("Informe o endereço da API da Softaway.");

        using var resposta = await _http.GetAsync($"{baseUrl}/api/assinaturas/{cnpj}", cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "Assinatura não encontrada.", cancellationToken));

        return await resposta.Content.ReadFromJsonAsync<AssinaturaRemota>(cancellationToken)
            ?? throw new InvalidOperationException("Assinatura sem endereço.");
    }

    private async Task<string> EntrarNaLojaAsync(string endereco, X509Certificate2 certificado, string cnpj, CancellationToken cancellationToken)
    {
        var baseUrl = endereco.Trim().TrimEnd('/');
        using var desafioResposta = await _http.PostAsJsonAsync($"{baseUrl}/api/contador/desafios", new { cnpj }, cancellationToken);
        if (!desafioResposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(desafioResposta, "A API do cliente não reconhece este CNPJ.", cancellationToken));

        var desafio = await desafioResposta.Content.ReadFromJsonAsync<DesafioRemoto>(cancellationToken)
            ?? throw new InvalidOperationException("Desafio vazio.");
        using var rsa = certificado.GetRSAPrivateKey()
            ?? throw new InvalidOperationException("O certificado não permite assinar.");
        var assinatura = Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(desafio.Nonce), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        using var sessaoResposta = await _http.PostAsJsonAsync($"{baseUrl}/api/contador/sessoes", new
        {
            cnpj,
            certificado = Convert.ToBase64String(certificado.Export(X509ContentType.Cert)),
            nonce = desafio.Nonce,
            assinatura
        }, cancellationToken);
        if (!sessaoResposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(sessaoResposta, "Não foi possível entrar na API do cliente.", cancellationToken));

        var sessao = await sessaoResposta.Content.ReadFromJsonAsync<SessaoRemota>(cancellationToken)
            ?? throw new InvalidOperationException("Sessão vazia.");
        return sessao.AccessToken;
    }

    private static X509Certificate2 Abrir(byte[] pfx, string senha)
    {
        try
        {
            return X509CertificateLoader.LoadPkcs12(pfx, senha, X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("Senha do certificado não confere.");
        }
    }

    private static string CnpjDoCertificado(X509Certificate2 certificado)
    {
        var cnpj = CnpjCertificado.DeTexto(certificado.Subject);
        if (cnpj is null)
        {
            foreach (var extensao in certificado.Extensions)
            {
                cnpj = CnpjCertificado.DeTexto(extensao.Format(false));
                if (cnpj is not null)
                    break;
            }
        }

        return cnpj ?? throw new InvalidOperationException("O certificado não tem CNPJ.");
    }

    private static async Task<string> MensagemAsync(HttpResponseMessage resposta, string padrao, CancellationToken cancellationToken)
    {
        try
        {
            var corpo = await resposta.Content.ReadFromJsonAsync<MensagemRemota>(cancellationToken);
            return string.IsNullOrWhiteSpace(corpo?.Mensagem) ? padrao : corpo.Mensagem;
        }
        catch
        {
            return padrao;
        }
    }

    private sealed record AssinaturaRemota(string Cnpj, string Nome, string EnderecoApi);
    private sealed record DesafioRemoto(string Nonce);
    private sealed record SessaoRemota(string AccessToken);
    private sealed record MensagemRemota(string? Mensagem);
}

public sealed record VendaRemota(Guid Id, string Ticket, DateTime VendidaEm, decimal Total, string Status, string? Chave, int Serie, int Numero, string StatusFiscal, bool TemEvento);

public sealed record ItemRemoto(string Nome, string Sku, decimal Quantidade, decimal Preco, decimal Subtotal);

public sealed record PagamentoRemoto(string Descricao, decimal Valor);

public sealed record VendaDetalheRemota(
    Guid Id,
    string Ticket,
    DateTime VendidaEm,
    decimal Total,
    string Status,
    string? Chave,
    string StatusFiscal,
    bool TemEvento,
    IReadOnlyList<ItemRemoto> Itens,
    IReadOnlyList<PagamentoRemoto> Pagamentos);
