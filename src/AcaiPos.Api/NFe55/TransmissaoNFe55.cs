using System.Data;
using System.Security.Cryptography.X509Certificates;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.NFe55;

public sealed class TransmissaoNFe55
{
    private readonly CentralDbContext _db;
    private readonly CustodiaCertificadoNFe55 _custodia;
    private readonly ICanalSefazNFe55 _canal;
    private readonly TimeSpan _esperaMinima;

    public TransmissaoNFe55(
        CentralDbContext db,
        CustodiaCertificadoNFe55 custodia,
        ICanalSefazNFe55 canal,
        TimeSpan? esperaMinima = null)
    {
        _db = db;
        _custodia = custodia;
        _canal = canal;
        _esperaMinima = esperaMinima is { } valor && valor > TimeSpan.Zero ? valor : TimeSpan.FromSeconds(1);
    }

    public Func<DateTime> Agora { get; set; } = () => DateTime.UtcNow;

    public Func<CancellationToken, Task>? AntesDeConfirmar { get; set; }

    public async Task<TentativaEmissaoNFe55> TransmitirAsync(Guid emissaoId, CancellationToken cancellationToken = default)
    {
        var (emissao, tentativa, posse) = await AssumirParaEnvioAsync(emissaoId, cancellationToken);
        if (posse.Length == 0)
            return tentativa;

        var certificado = await _custodia.AbrirAsync(emissao.EmpresaId, emissao.CnpjEmitente, cancellationToken);
        RetornoSefazNFe55 retorno;
        try
        {
            retorno = _canal.Autorizar(tentativa.XmlAssinado!, certificado, CodigoUf(emissao.Chave!), emissao.Ambiente);
        }
        catch (FalhaComunicacaoSefazNFe55)
        {
            return await RegistrarFalhaDeEnvioAsync(tentativa.Id, posse, cancellationToken);
        }
        finally
        {
            certificado.Dispose();
        }

        return await GravarRetornoAsync(emissao.Id, tentativa.Id, posse, retorno, consultaRecibo: false, cancellationToken);
    }

    public async Task<TentativaEmissaoNFe55> ConsultarReciboAsync(Guid emissaoId, CancellationToken cancellationToken = default)
    {
        var emissao = await _db.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissaoId, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
        if (tentativa.Situacao != EstadoTentativaNFe55.AguardandoConfirmacao || tentativa.NRec is null)
            throw new NFe55Exception("A consulta do recibo exige uma tentativa aguardando confirmação.");
        if (tentativa.ProximaConsultaReciboUtc is null || Agora() < tentativa.ProximaConsultaReciboUtc)
            throw new NFe55Exception("A consulta do recibo ainda não pode ser feita.");

        var certificado = await _custodia.AbrirAsync(emissao.EmpresaId, emissao.CnpjEmitente, cancellationToken);
        RetornoSefazNFe55 retorno;
        try
        {
            retorno = _canal.ConsultarRecibo(tentativa.NRec, certificado, CodigoUf(emissao.Chave!), emissao.Ambiente);
        }
        finally
        {
            certificado.Dispose();
        }

        return await GravarRetornoAsync(emissao.Id, tentativa.Id, null, retorno, consultaRecibo: true, cancellationToken);
    }

    public async Task<TentativaEmissaoNFe55> ConsultarChaveAsync(Guid emissaoId, CancellationToken cancellationToken = default)
    {
        var emissao = await _db.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissaoId, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
        if (tentativa.Situacao != EstadoTentativaNFe55.Desconhecida || tentativa.NRec is not null)
            throw new NFe55Exception("A consulta pela chave exige resultado desconhecido e ausência de recibo.");

        var certificado = await _custodia.AbrirAsync(emissao.EmpresaId, emissao.CnpjEmitente, cancellationToken);
        RetornoSefazNFe55 retorno;
        try
        {
            retorno = _canal.ConsultarChave(emissao.Chave!, certificado, CodigoUf(emissao.Chave!), emissao.Ambiente);
        }
        finally
        {
            certificado.Dispose();
        }

        var decisao = DecisaoRetornoSefazNFe55.Decidir(retorno);
        if (decisao.Tipo == TipoDecisaoRetornoNFe55.Aguardando)
            throw new NFe55Exception("A consulta pela chave não substitui o recibo.");

        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var gravada = await _db.TentativasEmissaoNFe55.SingleAsync(x => x.Id == tentativa.Id, cancellationToken);
        var emissaoRastreada = await _db.EmissoesNFe55.SingleAsync(x => x.Id == emissao.Id, cancellationToken);
        if (gravada.Situacao != EstadoTentativaNFe55.Desconhecida || gravada.NRec is not null)
            throw new NFe55Exception("A consulta pela chave exige resultado desconhecido e ausência de recibo.");

        if (decisao.Tipo == TipoDecisaoRetornoNFe55.ChaveInexistente)
            gravada.RegistrarChaveInexistente(decisao.XMotivo, retorno.XmlRetorno);
        else
            AplicarDefinitivo(emissaoRastreada, gravada, decisao, retorno);

        if (AntesDeConfirmar is not null)
            await AntesDeConfirmar(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return gravada;
    }

    private async Task<(EmissaoNFe55 Emissao, TentativaEmissaoNFe55 Tentativa, string Posse)> AssumirParaEnvioAsync(
        Guid emissaoId,
        CancellationToken cancellationToken)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var emissao = await _db.EmissoesNFe55.SingleAsync(x => x.Id == emissaoId, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
        if (emissao.Ambiente != AmbienteNFe55.Homologacao)
            throw new NFe55Exception("Este corte transmite apenas em homologação.");
        if (tentativa.Situacao is EstadoTentativaNFe55.Autorizada or EstadoTentativaNFe55.Rejeitada or EstadoTentativaNFe55.Denegada)
        {
            await transacao.CommitAsync(cancellationToken);
            return (emissao, tentativa, string.Empty);
        }

        if (tentativa.Situacao == EstadoTentativaNFe55.AguardandoConfirmacao)
            throw new NFe55Exception("A tentativa aguarda a consulta do recibo.");
        if (tentativa.Situacao == EstadoTentativaNFe55.Desconhecida)
            throw new NFe55Exception("A tentativa desconhecida é recuperada pela consulta da chave.");
        if (tentativa.Situacao != EstadoTentativaNFe55.NaoTransmitida)
            throw new NFe55Exception("A tentativa já está em processamento.");
        if (!tentativa.PossuiAssinatura || emissao.Estado != EstadoEmissaoNFe55.Assinado || emissao.Chave is null)
            throw new NFe55Exception("A transmissão exige o XML assinado já gravado.");

        var posse = Guid.NewGuid().ToString("N");
        tentativa.Assumir(posse, Agora(), TimeSpan.FromMinutes(2));
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return (emissao, tentativa, posse);
    }

    private async Task<TentativaEmissaoNFe55> RegistrarFalhaDeEnvioAsync(Guid tentativaId, string posse, CancellationToken cancellationToken)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.SingleAsync(x => x.Id == tentativaId, cancellationToken);
        if (tentativa.Situacao != EstadoTentativaNFe55.EmProcessamento || tentativa.PosseId != posse)
            throw new NFe55Exception("A tentativa mudou antes do registro da falha de comunicação.");

        tentativa.RegistrarAusenciaDeResposta();
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return tentativa;
    }

    private async Task<TentativaEmissaoNFe55> GravarRetornoAsync(
        Guid emissaoId,
        Guid tentativaId,
        string? posse,
        RetornoSefazNFe55 retorno,
        bool consultaRecibo,
        CancellationToken cancellationToken)
    {
        var decisao = DecisaoRetornoSefazNFe55.Decidir(retorno);
        if (consultaRecibo && decisao.Tipo == TipoDecisaoRetornoNFe55.ChaveInexistente)
            throw new NFe55Exception("A consulta do recibo não responde com chave inexistente.");

        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var emissao = await _db.EmissoesNFe55.SingleAsync(x => x.Id == emissaoId, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.SingleAsync(x => x.Id == tentativaId, cancellationToken);
        if (consultaRecibo)
        {
            if (tentativa.Situacao is EstadoTentativaNFe55.Autorizada or EstadoTentativaNFe55.Rejeitada or EstadoTentativaNFe55.Denegada)
            {
                await transacao.CommitAsync(cancellationToken);
                return tentativa;
            }

            if (tentativa.Situacao != EstadoTentativaNFe55.AguardandoConfirmacao)
                throw new NFe55Exception("A consulta do recibo exige uma tentativa aguardando confirmação.");
        }
        else if (tentativa.Situacao is EstadoTentativaNFe55.Autorizada or EstadoTentativaNFe55.Rejeitada or EstadoTentativaNFe55.Denegada)
        {
            await transacao.CommitAsync(cancellationToken);
            return tentativa;
        }
        else if (tentativa.Situacao != EstadoTentativaNFe55.EmProcessamento || tentativa.PosseId != posse)
        {
            throw new NFe55Exception("A tentativa mudou antes da gravação do retorno.");
        }

        if (decisao.Tipo == TipoDecisaoRetornoNFe55.Aguardando)
        {
            var recibo = decisao.NRec ?? tentativa.NRec ?? throw new NFe55Exception("O aguardo exige o recibo da SEFAZ.");
            var segundos = SegundosDeEspera(decisao.TMedSegundos, tentativa.TMedSegundos);
            tentativa.RegistrarAguardo(decisao.CStat, decisao.XMotivo, recibo, segundos, retorno.XmlRetorno, Agora().AddSeconds(segundos));
        }
        else
        {
            AplicarDefinitivo(emissao, tentativa, decisao, retorno);
        }

        if (AntesDeConfirmar is not null)
            await AntesDeConfirmar(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return tentativa;
    }

    private static void AplicarDefinitivo(EmissaoNFe55 emissao, TentativaEmissaoNFe55 tentativa, DecisaoRetornoSefazNFe55 decisao, RetornoSefazNFe55 retorno)
    {
        switch (decisao.Tipo)
        {
            case TipoDecisaoRetornoNFe55.Autorizada:
                tentativa.RegistrarAutorizacao(decisao.CStat, decisao.XMotivo, decisao.NProt!, retorno.XmlRetorno, retorno.XmlProc);
                emissao.MarcarAutorizada();
                break;
            case TipoDecisaoRetornoNFe55.Denegada:
                tentativa.RegistrarDenegacao(decisao.CStat, decisao.XMotivo, decisao.NProt, retorno.XmlRetorno);
                emissao.MarcarDenegada();
                break;
            case TipoDecisaoRetornoNFe55.Rejeitada:
                tentativa.RegistrarRejeicao(decisao.CStat, decisao.XMotivo, decisao.NProt, retorno.XmlRetorno);
                emissao.MarcarRejeitada();
                break;
            default:
                throw new NFe55Exception("O retorno da SEFAZ não tem resultado definitivo.");
        }
    }

    private int SegundosDeEspera(int? informado, int? gravado)
    {
        var segundos = informado is > 0 ? informado.Value
            : gravado is > 0 ? gravado.Value
            : (int)Math.Ceiling(_esperaMinima.TotalSeconds);
        return Math.Max(1, segundos);
    }

    private static int CodigoUf(string? chave)
    {
        if (chave is not { Length: 44 } || !int.TryParse(chave.AsSpan(0, 2), out var codigo))
            throw new NFe55Exception("A chave de acesso não informa a UF.");
        return codigo;
    }
}
