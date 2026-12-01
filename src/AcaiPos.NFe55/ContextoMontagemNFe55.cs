using Unimake.Business.DFe.Servicos;

namespace AcaiPos.NFe55;

public sealed record ContextoMontagemNFe55(
    bool IbsCbsEmVigor,
    bool IsEmVigor,
    string VersaoSchema,
    string VerProc,
    int Modelo,
    int TipoImpressao,
    int TipoEmissao,
    int Finalidade,
    int ModalidadeFrete,
    string NomeHomologacao)
{
    public static ContextoMontagemNFe55 Efetivo(PoliticaVigenciaReforma? politica = null)
    {
        politica ??= PoliticaVigenciaReforma.Atual;
        return new ContextoMontagemNFe55(
            politica.IbsCbsEmVigor,
            politica.IsEmVigor,
            "4.00",
            "Eximio",
            55,
            (int)FormatoImpressaoDANFE.NormalRetrato,
            (int)Unimake.Business.DFe.Servicos.TipoEmissao.Normal,
            (int)FinalidadeNFe.Normal,
            (int)Unimake.Business.DFe.Servicos.ModalidadeFrete.SemOcorrenciaTransporte,
            ComandoNFe55.NomeDestinatarioHomologacao);
    }
}
