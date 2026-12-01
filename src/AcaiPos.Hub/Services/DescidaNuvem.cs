using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;
using AcaiPos.Hub.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Services;

public sealed class DescidaNuvem : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<DescidaNuvem> _logger;

    public DescidaNuvem(
        IServiceProvider services,
        IConfiguration configuration,
        IHttpClientFactory http,
        ILogger<DescidaNuvem> logger)
    {
        _services = services;
        _configuration = configuration;
        _http = http;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CicloAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // #region agent log
                Depurar("H3", "DescidaNuvem.cs:ExecuteAsync", "ciclo falhou", new { tipo = ex.GetType().FullName, ex.Message, inner = ex.InnerException?.Message });
                // #endregion
                _logger.LogWarning(ex, "Descida do hub não concluiu o ciclo.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CicloAsync(CancellationToken cancellationToken)
    {
        var endereco = _configuration["Hub:EnderecoApi"]?.Trim().TrimEnd('/');
        var terminalTexto = _configuration["Hub:TerminalId"];
        if (!Guid.TryParse(terminalTexto, out var terminalId) || terminalId == Guid.Empty)
        {
            // #region agent log
            Depurar("H1", "DescidaNuvem.cs:CicloAsync", "ciclo abortou sem terminal", new { terminalTexto });
            // #endregion
            return;
        }
        var segredo = _configuration["Hub:Segredo"];
        if (string.IsNullOrWhiteSpace(endereco) || string.IsNullOrWhiteSpace(segredo))
        {
            // #region agent log
            Depurar("H1", "DescidaNuvem.cs:CicloAsync", "ciclo abortou sem endereco ou segredo", new { temEndereco = !string.IsNullOrWhiteSpace(endereco), temSegredo = !string.IsNullOrWhiteSpace(segredo) });
            // #endregion
            return;
        }

        var http = _http.CreateClient(nameof(DescidaNuvem));
        var token = await TokenAsync(http, endereco, terminalId, segredo, cancellationToken);
        if (token is null)
        {
            // #region agent log
            Depurar("H2", "DescidaNuvem.cs:CicloAsync", "token nulo", new { endereco, terminalId });
            // #endregion
            return;
        }

        var lojaId = LojaDoToken(token);
        if (lojaId == Guid.Empty)
        {
            // #region agent log
            Depurar("H2", "DescidaNuvem.cs:CicloAsync", "loja vazia no token", new { partes = token.Split('.').Length });
            // #endregion
            return;
        }

        // #region agent log
        Depurar("H2", "DescidaNuvem.cs:CicloAsync", "token ok", new { lojaId, terminalId });
        // #endregion

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
        var cursor = await db.Cursores.SingleOrDefaultAsync(item => item.Id == 1, cancellationToken);
        if (cursor is null)
        {
            cursor = new CursorDescida { Id = 1, LojaId = lojaId };
            db.Cursores.Add(cursor);
        }

        cursor.LojaId = lojaId;
        if (await DescerCatalogoAsync(http, endereco, token, db, cursor, cancellationToken))
            cursor.CatalogoLidoEm = DateTime.UtcNow;
        if (await DescerPessoasAsync(http, endereco, token, db, cursor, clientes: true, cancellationToken))
            cursor.ClientesLidoEm = DateTime.UtcNow;
        if (await DescerPessoasAsync(http, endereco, token, db, cursor, clientes: false, cancellationToken))
            cursor.VendedoresLidoEm = DateTime.UtcNow;
        if (await DescerUsuariosAsync(http, endereco, token, db, cursor, cancellationToken))
        {
            cursor.UsuariosLidoEm = DateTime.UtcNow;
            cursor.UsuariosPapelLido = true;
        }
        // #region agent log
        Depurar("H3", "DescidaNuvem.cs:CicloAsync", "antes de gravar", new
        {
            produtos = db.ChangeTracker.Entries<EspelhoProduto>().Count(),
            skusNulos = db.ChangeTracker.Entries<EspelhoProduto>().Count(item => item.Entity.Sku is null)
        });
        // #endregion
        await db.SaveChangesAsync(cancellationToken);
        // #region agent log
        Depurar("H3", "DescidaNuvem.cs:CicloAsync", "gravou", new { catalogoLidoEm = cursor.CatalogoLidoEm });
        // #endregion
        var orcamentos = scope.ServiceProvider.GetRequiredService<OrcamentoService>();
        await orcamentos.EnviarClientesPendentesAsync(cancellationToken);
        var pedidos = scope.ServiceProvider.GetRequiredService<PedidoService>();
        await SincronizarWhatsAppAsync(http, endereco, token, pedidos, cancellationToken);
    }

    private async Task SincronizarWhatsAppAsync(
        HttpClient http,
        string endereco,
        string token,
        PedidoService pedidos,
        CancellationToken cancellationToken)
    {
        try
        {
            using var consulta = new HttpRequestMessage(HttpMethod.Get, $"{endereco}/api/whatsapp/pedidos");
            consulta.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resposta = await http.SendAsync(consulta, cancellationToken);
            if (!resposta.IsSuccessStatusCode)
                return;
            var lote = await resposta.Content.ReadFromJsonAsync<LoteWhatsApp>(JsonLote.Opcoes, cancellationToken);
            if (lote is null)
                return;
            foreach (var linha in lote.Pedidos)
            {
                var remoto = linha.Pedido;
                try
                {
                    await pedidos.GravarAsync(remoto, cancellationToken);
                }
                catch (DomainException ex) when (ex.Message.Contains("já existe", StringComparison.OrdinalIgnoreCase))
                {
                    await pedidos.SincronizarCobrancaAsync(remoto.Id, remoto.CobrancaPix, remoto.ReferenciaPix, cancellationToken);
                }

                using var acuso = new HttpRequestMessage(HttpMethod.Post, $"{endereco}/api/whatsapp/pedidos/{remoto.Id}/acusar")
                {
                    Content = JsonContent.Create(new AcusoWhatsApp { VersaoCobranca = linha.VersaoCobranca }, options: JsonLote.Opcoes)
                };
                acuso.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var acusado = await http.SendAsync(acuso, cancellationToken);
            }

            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            var locais = await db.Pedidos.Where(item => item.Canal == CanalPedido.WhatsApp).ToListAsync(cancellationToken);
            foreach (var local in locais)
            {
                using var status = new HttpRequestMessage(HttpMethod.Post, $"{endereco}/api/whatsapp/pedidos/{local.Id}/status")
                {
                    Content = JsonContent.Create(new StatusWhatsApp { Status = local.Status }, options: JsonLote.Opcoes)
                };
                status.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var enviado = await http.SendAsync(status, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Pedidos de WhatsApp não desceram neste ciclo.");
        }
    }

    private static async Task<string?> TokenAsync(
        HttpClient http,
        string endereco,
        Guid terminalId,
        string segredo,
        CancellationToken cancellationToken)
    {
        using var resposta = await http.PostAsJsonAsync(
            $"{endereco}/api/tokens",
            new { terminalId, segredo },
            JsonLote.Opcoes,
            cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            return null;

        var corpo = await resposta.Content.ReadFromJsonAsync<TokenHub>(JsonLote.Opcoes, cancellationToken);
        return string.IsNullOrWhiteSpace(corpo?.AccessToken) ? null : corpo.AccessToken;
    }

    private static async Task<bool> DescerCatalogoAsync(
        HttpClient http,
        string endereco,
        string token,
        HubDbContext db,
        CursorDescida cursor,
        CancellationToken cancellationToken)
    {
        var caminho = cursor.CatalogoLidoEm is null
            ? $"{endereco}/api/catalogo"
            : $"{endereco}/api/catalogo?desde={Uri.EscapeDataString(cursor.CatalogoLidoEm.Value.ToString("o"))}";
        using var request = new HttpRequestMessage(HttpMethod.Get, caminho);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await http.SendAsync(request, cancellationToken);
        // #region agent log
        Depurar("H4", "DescidaNuvem.cs:DescerCatalogoAsync", "resposta catalogo", new { status = (int)resposta.StatusCode });
        // #endregion
        if (!resposta.IsSuccessStatusCode)
            return false;

        CatalogoRecebido? catalogo;
        try
        {
            catalogo = await resposta.Content.ReadFromJsonAsync<CatalogoRecebido>(JsonLote.Opcoes, cancellationToken);
        }
        catch (Exception ex)
        {
            // #region agent log
            Depurar("H5", "DescidaNuvem.cs:DescerCatalogoAsync", "json catalogo falhou", new { tipo = ex.GetType().Name, ex.Message });
            // #endregion
            throw;
        }

        if (catalogo is null)
        {
            // #region agent log
            Depurar("H5", "DescidaNuvem.cs:DescerCatalogoAsync", "catalogo nulo", new { });
            // #endregion
            return false;
        }

        // #region agent log
        Depurar("H5", "DescidaNuvem.cs:DescerCatalogoAsync", "catalogo lido", new
        {
            categorias = catalogo.Categorias?.Count,
            produtos = catalogo.Produtos?.Count,
            formas = catalogo.FormasPagamento?.Count,
            skusNulos = catalogo.Produtos?.Count(item => string.IsNullOrWhiteSpace(item.Sku))
        });
        // #endregion

        foreach (var recebida in catalogo.Categorias)
        {
            var atual = await db.Categorias.FirstOrDefaultAsync(item => item.Id == recebida.Id, cancellationToken);
            if (atual is null)
            {
                atual = new EspelhoCategoria { Id = recebida.Id, LojaId = cursor.LojaId };
                db.Categorias.Add(atual);
            }

            atual.LojaId = cursor.LojaId;
            atual.Name = recebida.Name;
            atual.SortOrder = recebida.SortOrder;
            atual.IsActive = recebida.IsActive && recebida.DeletedAt is null;
            atual.IsDefault = recebida.IsDefault && atual.IsActive;
            atual.UpdatedAt = recebida.UpdatedAt;
            atual.DeletedAt = recebida.DeletedAt;
        }

        foreach (var recebido in catalogo.Produtos)
        {
            var atual = await db.Produtos.FirstOrDefaultAsync(item => item.Id == recebido.Id, cancellationToken);
            if (atual is null)
            {
                atual = new EspelhoProduto { Id = recebido.Id, LojaId = cursor.LojaId };
                db.Produtos.Add(atual);
            }

            atual.LojaId = cursor.LojaId;
            atual.Name = recebido.Name;
            atual.Sku = string.IsNullOrWhiteSpace(recebido.Sku) ? string.Empty : recebido.Sku.Trim();
            atual.Barcode = recebido.Barcode;
            atual.CategoryIdsJson = JsonSerializer.Serialize(recebido.CategoryIds, JsonLote.Opcoes);
            atual.SalePrice = recebido.SalePrice;
            atual.StockQuantity = recebido.StockQuantity;
            atual.IsActive = recebido.IsActive && recebido.DeletedAt is null;
            atual.UpdatedAt = recebido.UpdatedAt;
            atual.DeletedAt = recebido.DeletedAt;
        }

        foreach (var conjunto in catalogo.Imagens ?? [])
        {
            var atual = db.Produtos.Local.FirstOrDefault(item => item.Id == conjunto.ProductId)
                ?? await db.Produtos.FirstOrDefaultAsync(item => item.Id == conjunto.ProductId, cancellationToken);
            if (atual is null)
                continue;

            atual.ImagemVitrine = conjunto.Imagens.FirstOrDefault(item => item.EhVitrine)?.Conteudo;
        }

        foreach (var recebida in catalogo.FormasPagamento)
        {
            var atual = await db.Formas.FirstOrDefaultAsync(item => item.Id == recebida.Id, cancellationToken);
            if (atual is null)
            {
                atual = new EspelhoForma { Id = recebida.Id, LojaId = cursor.LojaId };
                db.Formas.Add(atual);
            }

            atual.LojaId = cursor.LojaId;
            atual.Descricao = recebida.Descricao;
            atual.Ordem = recebida.Ordem;
            atual.IsEnable = recebida.IsEnable && recebida.DeletedAt is null;
            atual.UpdatedAt = recebida.UpdatedAt;
            atual.DeletedAt = recebida.DeletedAt;
        }

        return true;
    }

    private static async Task<bool> DescerPessoasAsync(
        HttpClient http,
        string endereco,
        string token,
        HubDbContext db,
        CursorDescida cursor,
        bool clientes,
        CancellationToken cancellationToken)
    {
        var lidoEm = clientes ? cursor.ClientesLidoEm : cursor.VendedoresLidoEm;
        var recurso = clientes ? "clientes" : "vendedores";
        var caminho = lidoEm is null
            ? $"{endereco}/api/{recurso}"
            : $"{endereco}/api/{recurso}?desde={Uri.EscapeDataString(lidoEm.Value.ToString("o"))}";
        using var request = new HttpRequestMessage(HttpMethod.Get, caminho);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await http.SendAsync(request, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            return false;

        var corpo = await resposta.Content.ReadFromJsonAsync<PessoasRecebidas>(JsonLote.Opcoes, cancellationToken);
        if (corpo is null)
            return false;

        var papel = clientes ? "cliente" : "vendedor";
        foreach (var recebida in corpo.Pessoas)
        {
            var atual = await db.Pessoas.FirstOrDefaultAsync(
                item => item.Id == recebida.Id && item.Papel == papel,
                cancellationToken);
            if (atual is not null && atual.UpdatedAt is not null && recebida.UpdatedAt is not null
                && atual.UpdatedAt.Value.Ticks > recebida.UpdatedAt.Value.Ticks)
                continue;

            if (atual is null)
            {
                atual = new EspelhoPessoa { Id = recebida.Id, Papel = papel, LojaId = cursor.LojaId };
                db.Pessoas.Add(atual);
            }

            atual.LojaId = cursor.LojaId;
            atual.Nome = recebida.Nome;
            atual.Documento = recebida.Documento;
            atual.Telefone = recebida.Telefone;
            atual.TelefoneSecundario = recebida.TelefoneSecundario;
            atual.Foto = recebida.Foto;
            atual.PendenteEnvio = false;
            atual.UpdatedAt = recebida.UpdatedAt;
            atual.DeletedAt = recebida.DeletedAt;
            if (clientes)
                await EnderecosPessoa.SubstituirAsync(db, atual.Id, recebida.Enderecos, cancellationToken);
        }

        return true;
    }

    private static async Task<bool> DescerUsuariosAsync(
        HttpClient http,
        string endereco,
        string token,
        HubDbContext db,
        CursorDescida cursor,
        CancellationToken cancellationToken)
    {
        var caminho = cursor.UsuariosPapelLido && cursor.UsuariosLidoEm is not null
            ? $"{endereco}/api/usuarios?desde={Uri.EscapeDataString(cursor.UsuariosLidoEm.Value.ToString("o"))}"
            : $"{endereco}/api/usuarios";
        using var request = new HttpRequestMessage(HttpMethod.Get, caminho);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await http.SendAsync(request, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            return false;

        var corpo = await resposta.Content.ReadFromJsonAsync<UsuariosRecebidos>(JsonLote.Opcoes, cancellationToken);
        if (corpo is null)
            return false;

        foreach (var recebido in corpo.Usuarios)
        {
            var atual = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == recebido.Id, cancellationToken);
            if (atual is null)
            {
                atual = new EspelhoUsuario { Id = recebido.Id, LojaId = cursor.LojaId };
                db.Usuarios.Add(atual);
            }

            atual.LojaId = cursor.LojaId;
            atual.Nome = recebido.Nome;
            atual.Username = recebido.Username.Trim().ToLowerInvariant();
            atual.PinHash = recebido.PinHash;
            atual.Papel = (int)recebido.Papel;
            atual.Permissoes = recebido.Permissoes is { Count: > 0 }
                ? string.Join(' ', recebido.Permissoes)
                : null;
            atual.IsActive = recebido.IsActive && recebido.DeletedAt is null;
            atual.UpdatedAt = recebido.UpdatedAt;
            atual.DeletedAt = recebido.DeletedAt;
        }

        return true;
    }

    private static Guid LojaDoToken(string jwt)
    {
        var partes = jwt.Split('.');
        if (partes.Length < 2)
            return Guid.Empty;

        var json = Encoding.UTF8.GetString(Base64Url(partes[1]));
        using var documento = JsonDocument.Parse(json);
        if (!documento.RootElement.TryGetProperty("store_id", out var loja) || loja.ValueKind != JsonValueKind.String)
            return Guid.Empty;

        return Guid.TryParse(loja.GetString(), out var id) ? id : Guid.Empty;
    }

    private static byte[] Base64Url(string texto)
    {
        var padded = texto.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }

    private sealed record TokenHub(string? AccessToken);

    // #region agent log
    private static void Depurar(string hypothesisId, string location, string message, object data)
    {
        try
        {
            var linha = JsonSerializer.Serialize(new
            {
                sessionId = "d8035e",
                hypothesisId,
                location,
                message,
                data,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            File.AppendAllText(@"c:\Users\Softaway\source\repos\carlosjoanestests\.cursor\debug-d8035e.log", linha + "\n");
        }
        catch
        {
        }
    }
    // #endregion
}
