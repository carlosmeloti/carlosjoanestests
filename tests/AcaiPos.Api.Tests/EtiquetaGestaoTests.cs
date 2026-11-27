using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Domain.Etiquetas;

namespace AcaiPos.Api.Tests;

public class EtiquetaGestaoTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Cria_Lista_E_Mantem_Um_Padrao_Por_Loja()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "etiq");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);

        var primeira = await ambiente.Client.PostAsJsonAsync("/api/gestao/etiquetas", Modelo("Gôndola", padrao: true), Json);
        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        var gondola = (await primeira.Content.ReadFromJsonAsync<ModeloEtiquetaGestao>(Json))!;
        Assert.True(gondola.Padrao);
        Assert.Equal(3, gondola.Elementos.Count);
        Assert.Contains(gondola.Elementos, item => item.Propriedade == PropriedadeEtiqueta.Nome && item.Xmm == 2 && item.Ymm == 2);

        var segunda = await ambiente.Client.PostAsJsonAsync("/api/gestao/etiquetas", Modelo("Preço", padrao: true), Json);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        var preco = (await segunda.Content.ReadFromJsonAsync<ModeloEtiquetaGestao>(Json))!;
        Assert.True(preco.Padrao);

        var lista = await ambiente.Client.GetFromJsonAsync<ListaEtiquetasGestao>("/api/gestao/etiquetas", Json);
        Assert.Equal(2, lista!.Itens.Count);
        Assert.False(string.IsNullOrWhiteSpace(lista.NomeLoja));
        Assert.False(lista.Itens.Single(item => item.Id == gondola.Id).Padrao);
        Assert.True(lista.Itens.Single(item => item.Id == preco.Id).Padrao);

        gondola.Nome = "Gôndola alta";
        gondola.Padrao = false;
        gondola.LarguraPapelMm = 72;
        gondola.PosicaoNoPapel = AlinhamentoHorizontal.Centro;
        gondola.EspacoEntreLinhasMm = 8;
        gondola.Colunas = 2;
        gondola.EspacoEntreColunasMm = 2;
        var precoDoBloco = gondola.Elementos.Single(item => item.Propriedade == PropriedadeEtiqueta.Preco);
        precoDoBloco.Horizontal = AlinhamentoHorizontal.Centro;
        precoDoBloco.Vertical = AlinhamentoVertical.Fundo;
        gondola.Elementos = [precoDoBloco];
        var atualizada = await ambiente.Client.PutAsJsonAsync("/api/gestao/etiquetas/" + gondola.Id, gondola, Json);
        Assert.Equal(HttpStatusCode.OK, atualizada.StatusCode);
        var gravada = (await atualizada.Content.ReadFromJsonAsync<ModeloEtiquetaGestao>(Json))!;
        Assert.Equal("Gôndola alta", gravada.Nome);
        var unico = Assert.Single(gravada.Elementos);
        Assert.Equal(PropriedadeEtiqueta.Preco, unico.Propriedade);
        Assert.Equal(AlinhamentoHorizontal.Centro, unico.Horizontal);
        Assert.Equal(AlinhamentoVertical.Fundo, unico.Vertical);
        Assert.Equal(72, gravada.LarguraPapelMm);
        Assert.Equal(AlinhamentoHorizontal.Centro, gravada.PosicaoNoPapel);
        Assert.Equal(8m, gravada.EspacoEntreLinhasMm);
        Assert.Equal(2, gravada.Colunas);
        Assert.Equal(2m, gravada.EspacoEntreColunasMm);

        Assert.Equal(HttpStatusCode.OK, (await ambiente.Client.DeleteAsync("/api/gestao/etiquetas/" + gondola.Id)).StatusCode);
        var restante = await ambiente.Client.GetFromJsonAsync<ListaEtiquetasGestao>("/api/gestao/etiquetas", Json);
        Assert.Equal(preco.Id, Assert.Single(restante!.Itens).Id);
    }

    [Fact]
    public async Task Loja_Nao_Vê_Etiqueta_De_Outra_E_Recusa_Tamanho_E_Coluna()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var lojaA = await InscreverAsync(client, "LOJA-EA", "PDV-EA");
        await BootstrapAsync(client, lojaA.LojaId, "admin-ea");
        var lojaB = await InscreverAsync(client, "LOJA-EB", "PDV-EB");
        var tokenA = await EntrarAsync(client, "admin-ea");
        var tokenB = PessoaDaLoja(lojaB.LojaId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        var criada = await client.PostAsJsonAsync("/api/gestao/etiquetas", Modelo("A", true), Json);
        Assert.Equal(HttpStatusCode.OK, criada.StatusCode);
        var id = (await criada.Content.ReadFromJsonAsync<ModeloEtiquetaGestao>(Json))!.Id;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);
        var alheia = await client.GetFromJsonAsync<ListaEtiquetasGestao>("/api/gestao/etiquetas", Json);
        Assert.Empty(alheia!.Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/gestao/etiquetas/" + id, Modelo("B", false), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/gestao/etiquetas/" + id)).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PessoaSemCatalogo(lojaB.LojaId));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/gestao/etiquetas")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        var tamanho = Modelo("Ruim", false);
        tamanho.LarguraMm = 33;
        tamanho.AlturaMm = 10;
        var recusaTamanho = await client.PostAsJsonAsync("/api/gestao/etiquetas", tamanho, Json);
        Assert.Equal(HttpStatusCode.BadRequest, recusaTamanho.StatusCode);
        Assert.Contains("tamanho", await recusaTamanho.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var fileiras = Modelo("Larga", false);
        fileiras.Linhas = 2;
        var recusaFileira = await client.PostAsJsonAsync("/api/gestao/etiquetas", fileiras, Json);
        Assert.Equal(HttpStatusCode.BadRequest, recusaFileira.StatusCode);
        Assert.Contains("fileiras vem da impressão", await recusaFileira.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var fora = Modelo("Fora", false);
        fora.Elementos[0].Xmm = 80;
        var recusaFora = await client.PostAsJsonAsync("/api/gestao/etiquetas", fora, Json);
        Assert.Equal(HttpStatusCode.BadRequest, recusaFora.StatusCode);
        Assert.Contains("fora da etiqueta", await recusaFora.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private static ModeloEtiquetaGestao Modelo(string nome, bool padrao) => new()
    {
        Nome = nome,
        LarguraMm = 50,
        AlturaMm = 30,
        Colunas = 1,
        Linhas = 1,
        Padrao = padrao,
        Elementos =
        [
            new ElementoEtiquetaGestao { Propriedade = PropriedadeEtiqueta.Nome, Xmm = 2, Ymm = 2, LarguraMm = 46, AlturaMm = 8 },
            new ElementoEtiquetaGestao { Propriedade = PropriedadeEtiqueta.CodigoBarras, Xmm = 4, Ymm = 11, LarguraMm = 42, AlturaMm = 10 },
            new ElementoEtiquetaGestao { Propriedade = PropriedadeEtiqueta.Preco, Xmm = 2, Ymm = 22, LarguraMm = 46, AlturaMm = 6 }
        ]
    };

    private static async Task<Ambiente> PrepararAsync(ApiFactory factory, string sufixo)
    {
        var client = factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-" + sufixo, "PDV-" + sufixo);
        await BootstrapAsync(client, acesso.LojaId, "admin-" + sufixo);
        var pessoa = await EntrarAsync(client, "admin-" + sufixo);
        return new Ambiente(client, acesso.LojaId, pessoa);
    }

    private static async Task<Acesso> InscreverAsync(HttpClient client, string loja, string terminal)
    {
        using var inscricao = new HttpRequestMessage(HttpMethod.Post, "/api/inscricoes")
        {
            Content = JsonContent.Create(new InscricaoRequest(loja, loja, terminal, terminal))
        };
        inscricao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(inscricao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var criada = (await resposta.Content.ReadFromJsonAsync<InscricaoResponse>())!;
        var tokenResposta = await client.PostAsJsonAsync("/api/tokens", new TokenRequest(criada.TerminalId, criada.Segredo));
        var token = (await tokenResposta.Content.ReadFromJsonAsync<TokenResponse>())!;
        return new Acesso(criada.LojaId, token.AccessToken);
    }

    private static async Task BootstrapAsync(HttpClient client, Guid lojaId, string username)
    {
        using var inicial = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/inicial")
        {
            Content = JsonContent.Create(new UsuarioInicialRequest(lojaId, "Admin", username, "senha-admin", "1234"))
        };
        inicial.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(inicial)).StatusCode);
    }

    private static async Task<string> EntrarAsync(HttpClient client, string username)
    {
        var sessao = await client.PostAsJsonAsync("/api/sessoes", new SessaoPedido(username, "senha-admin"));
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        return (await sessao.Content.ReadFromJsonAsync<SessaoResponse>())!.AccessToken;
    }

    private static string PessoaDaLoja(Guid lojaId)
        => PessoaSemCatalogo(lojaId, "\"permissao\":\"catalogo.gerir\"");

    private static string PessoaSemCatalogo(Guid lojaId, string? extra = null)
    {
        static string Url(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var header = Url(Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));
        var exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var complemento = string.IsNullOrWhiteSpace(extra) ? string.Empty : "," + extra;
        var corpo = Url(Encoding.UTF8.GetBytes(
            "{\"iss\":\"" + Politicas.Emissor + "\",\"aud\":\"" + Politicas.AudienciaPessoa + "\",\"" + Politicas.ClaimUso + "\":\"" + Politicas.UsoPessoa + "\",\"store_id\":\"" + lojaId + "\",\"sub\":\"" + Guid.NewGuid() + "\",\"exp\":" + exp + complemento + "}"));
        var dados = Encoding.ASCII.GetBytes(header + "." + corpo);
        var assinatura = Url(HMACSHA256.HashData(Encoding.UTF8.GetBytes(new string('k', 48)), dados));
        return header + "." + corpo + "." + assinatura;
    }

    private sealed record Acesso(Guid LojaId, string Token);

    private sealed record Ambiente(HttpClient Client, Guid LojaId, string TokenPessoa);
}
