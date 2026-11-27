using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Tests;

public class MontadorLoteTests
{
    [Fact]
    public void Sale_Payload_Uses_Central_Store_And_Terminal_And_Keeps_The_Local_Id()
    {
        var vendaId = Guid.NewGuid();
        var caixaId = Guid.NewGuid();
        var lojaLocal = Guid.NewGuid();
        var terminalLocal = Guid.NewGuid();
        var lojaCentral = Guid.NewGuid();
        var terminalCentral = Guid.NewGuid();
        var agora = DateTime.UtcNow;
        var item = SaleItem.Restaurar(
            Guid.NewGuid(),
            vendaId,
            Guid.NewGuid(),
            "Açaí 500ml",
            "ACAI-500",
            1,
            15m,
            0,
            15m);
        var pagamento = Payment.Restaurar(
            Guid.NewGuid(),
            vendaId,
            FormaPagamento.IdDinheiro,
            "Dinheiro",
            15m,
            20m,
            5m,
            null,
            PaymentStatus.Confirmed,
            agora);
        var venda = Sale.Restaurar(
            vendaId,
            caixaId,
            terminalLocal,
            lojaLocal,
            Guid.NewGuid(),
            agora,
            15m,
            0,
            0,
            15m,
            SaleStatus.Completed,
            SaleOrigin.Pos,
            null,
            null,
            null,
            "0001",
            null,
            agora,
            agora,
            [item],
            [pagamento]);

        var corpo = MontadorLote.DeVenda(venda, [item], [pagamento], lojaCentral, terminalCentral);
        var json = JsonSerializer.Serialize(corpo, JsonLote.Opcoes);
        using var documento = JsonDocument.Parse(json);
        var enviada = documento.RootElement.GetProperty("vendas")[0];

        Assert.Equal(vendaId, enviada.GetProperty("id").GetGuid());
        Assert.Equal(caixaId, enviada.GetProperty("cashRegisterId").GetGuid());
        Assert.Equal(lojaCentral, enviada.GetProperty("storeId").GetGuid());
        Assert.Equal(terminalCentral, enviada.GetProperty("terminalId").GetGuid());
        Assert.NotEqual(lojaLocal, enviada.GetProperty("storeId").GetGuid());
        Assert.NotEqual(terminalLocal, enviada.GetProperty("terminalId").GetGuid());
        Assert.Equal(venda.StoreId, lojaLocal);
        Assert.Equal(venda.TerminalId, terminalLocal);
    }

    [Fact]
    public void Documento_Payload_Carries_The_Xml_And_The_Central_Store_Without_The_Sale()
    {
        var lojaCentral = Guid.NewGuid();
        var terminalCentral = Guid.NewGuid();
        var vendaId = Guid.NewGuid();
        var agora = DateTime.UtcNow;
        var documento = DocumentoFiscal.Criar(
            1,
            12,
            1,
            StatusDocumentoFiscal.Autorizada,
            agora,
            "35260100000000000000650010000000121000000012",
            "135260000000001",
            "100",
            "Autorizado",
            null,
            null,
            "<nfe>autorizada</nfe>");
        documento.VincularVenda(vendaId);

        var corpo = MontadorLote.DeDocumento(documento, lojaCentral, terminalCentral);
        var json = JsonSerializer.Serialize(corpo, JsonLote.Opcoes);
        using var lido = JsonDocument.Parse(json);

        Assert.Equal(0, lido.RootElement.GetProperty("vendas").GetArrayLength());
        var enviado = lido.RootElement.GetProperty("documentosFiscais")[0];
        Assert.Equal(documento.Id, enviado.GetProperty("id").GetGuid());
        Assert.Equal(vendaId, enviado.GetProperty("saleId").GetGuid());
        Assert.Equal(lojaCentral, enviado.GetProperty("storeId").GetGuid());
        Assert.Equal(terminalCentral, enviado.GetProperty("terminalId").GetGuid());
        Assert.Equal("<nfe>autorizada</nfe>", enviado.GetProperty("xml").GetString());
        Assert.Equal("Autorizada", enviado.GetProperty("status").GetString());
    }
}
