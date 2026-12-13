using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Simnac.App.Services;

/// <summary>
/// Wrapper para seletores nativos de arquivo no WinUI 3 Unpackaged.
/// Em aplicativos Unpackaged é obrigatório vincular o HWND da janela principal via InitializeWithWindow.
/// </summary>
public sealed class FilePickerService
{
    public async Task<string?> SelecionarArquivoEntradaAsync(IEnumerable<string> extensoes)
    {
        nint hwnd = AppServices.MainWindowHandle;
        if (hwnd == nint.Zero)
        {
            return null;
        }

        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };

        foreach (string ext in extensoes)
        {
            picker.FileTypeFilter.Add(ext);
        }

        InitializeWithWindow.Initialize(picker, hwnd);
        StorageFile? arquivo = await picker.PickSingleFileAsync();
        return arquivo?.Path;
    }

    public async Task<string?> SelecionarDestinoExportacaoAsync(
        string nomeSugerido,
        string descricaoTipo,
        string extensao)
    {
        nint hwnd = AppServices.MainWindowHandle;
        if (hwnd == nint.Zero)
        {
            return null;
        }

        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = nomeSugerido
        };

        picker.FileTypeChoices.Add(descricaoTipo, new List<string> { extensao });

        InitializeWithWindow.Initialize(picker, hwnd);
        StorageFile? arquivo = await picker.PickSaveFileAsync();
        return arquivo?.Path;
    }

    public async Task<string?> SelecionarPastaAsync()
    {
        nint hwnd = AppServices.MainWindowHandle;
        if (hwnd == nint.Zero)
        {
            return null;
        }

        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add("*");

        InitializeWithWindow.Initialize(picker, hwnd);
        StorageFolder? pasta = await picker.PickSingleFolderAsync();
        return pasta?.Path;
    }
}
