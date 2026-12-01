using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Services;

public interface INavigationService
{
    void ShowMain();

    void ShowUsuarios();

    void ShowClientes();

    void ShowProdutos();

    void ShowCategorias();

    void ShowFornecedores();

    void ShowFidelidade();

    void ShowFiscal();

    void ShowEtiquetas();

    void ShowImpressaoEtiquetas();

    void ShowNotas(NotaFiscalViewModel? nota = null);

    void ShowItemNota(NotaFiscalViewModel nota, ItemNotaLinha linha);

    void ShowEmitente(NotaFiscalViewModel nota);
}
