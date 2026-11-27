namespace AcaiPos.Contador.Services;

public sealed class SalvarArquivo : ISalvarArquivo
{
    public async Task SalvarAsync(string nome, byte[] conteudo)
    {
        var picker = new Windows.Storage.Pickers.FileSavePicker();
        var janela = Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
        if (janela is not null)
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(janela));

        var extensao = Path.GetExtension(nome);
        picker.SuggestedFileName = Path.GetFileNameWithoutExtension(nome);
        var rotulo = extensao switch
        {
            ".zip" => "Zip",
            ".pdf" => "PDF",
            _ => "XML"
        };
        picker.FileTypeChoices.Add(rotulo, new List<string> { string.IsNullOrWhiteSpace(extensao) ? ".xml" : extensao });
        var arquivo = await picker.PickSaveFileAsync();
        if (arquivo is null)
            return;

        await Windows.Storage.FileIO.WriteBytesAsync(arquivo, conteudo);
    }
}
