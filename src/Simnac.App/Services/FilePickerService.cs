using System.Runtime.InteropServices;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Simnac.App.Services;

/// <summary>
/// Wrapper para seletores nativos de arquivo, salvamento e pasta no WinUI 3 Unpackaged.
/// Usa IFileOpenDialog e IFileSaveDialog (Win32 COM) por serem 100% confiáveis em aplicativos
/// Unpackaged (mesmo quando executados após instalação Velopack ou com privilégios elevados).
/// </summary>
public sealed class FilePickerService
{
    private const int ErrorCancelled = unchecked((int)0x800704C7);
    private const uint FosOverwritePrompt = 0x00000002;
    private const uint FosPickFolders = 0x00000020;
    private const uint FosForceFileSystem = 0x00000040;
    private const uint FosPathMustExist = 0x00000800;
    private const uint FosFileMustExist = 0x00001000;
    private const uint SigdnFileSysPath = 0x80058000;

    public async Task<string?> SelecionarArquivoEntradaAsync(IEnumerable<string> extensoes)
    {
        nint hwnd = AppServices.MainWindowHandle;
        List<string> listaExt = extensoes
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : "." + e.ToLowerInvariant())
            .Distinct()
            .ToList();

        try
        {
            return AbrirDialogoArquivoWin32(hwnd, listaExt);
        }
        catch (Exception ex)
        {
            AppServices.Logger.Aviso($"Fallback para WinRT FileOpenPicker após erro no diálogo Win32: {ex.Message}");
        }

        if (hwnd == nint.Zero)
        {
            return null;
        }

        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };

        foreach (string ext in listaExt)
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
        string extNormalizada = extensao.StartsWith('.') ? extensao.ToLowerInvariant() : "." + extensao.ToLowerInvariant();

        try
        {
            return AbrirDialogoSalvarWin32(hwnd, nomeSugerido, descricaoTipo, extNormalizada);
        }
        catch (Exception ex)
        {
            AppServices.Logger.Aviso($"Fallback para WinRT FileSavePicker após erro no diálogo Win32: {ex.Message}");
        }

        if (hwnd == nint.Zero)
        {
            return null;
        }

        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = nomeSugerido
        };

        picker.FileTypeChoices.Add(descricaoTipo, new List<string> { extNormalizada });

        InitializeWithWindow.Initialize(picker, hwnd);
        StorageFile? arquivo = await picker.PickSaveFileAsync();
        return arquivo?.Path;
    }

    public async Task<string?> SelecionarPastaAsync()
    {
        nint hwnd = AppServices.MainWindowHandle;

        try
        {
            return AbrirDialogoPastaWin32(hwnd);
        }
        catch (Exception ex)
        {
            AppServices.Logger.Aviso($"Fallback para WinRT FolderPicker após erro no diálogo Win32: {ex.Message}");
        }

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

    private static string? AbrirDialogoArquivoWin32(nint ownerHwnd, List<string> extensoes)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialogClass();
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | FosForceFileSystem | FosPathMustExist | FosFileMustExist);
            dialog.SetTitle("Selecionar arquivo");

            if (extensoes.Count > 0)
            {
                string padraoTodos = string.Join(";", extensoes.Select(e => "*" + e));
                var filtros = new List<ComDlgFilterSpec>
                {
                    new() { Name = $"Arquivos suportados ({padraoTodos})", Spec = padraoTodos },
                    new() { Name = "Todos os arquivos (*.*)", Spec = "*.*" }
                };
                dialog.SetFileTypes((uint)filtros.Count, filtros.ToArray());
                dialog.SetFileTypeIndex(1);
            }

            int hr = dialog.Show(ownerHwnd);
            if (hr == ErrorCancelled)
            {
                return null;
            }

            if (hr < 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            dialog.GetResult(out IShellItem item);
            try
            {
                item.GetDisplayName(SigdnFileSysPath, out string path);
                return path;
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }

    private static string? AbrirDialogoSalvarWin32(nint ownerHwnd, string nomeSugerido, string descricaoTipo, string extensao)
    {
        var dialog = (IFileSaveDialog)new FileSaveDialogClass();
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | FosForceFileSystem | FosPathMustExist | FosOverwritePrompt);
            dialog.SetTitle("Salvar arquivo");
            dialog.SetFileName(nomeSugerido);
            dialog.SetDefaultExtension(extensao.TrimStart('.'));

            var filtros = new[]
            {
                new ComDlgFilterSpec { Name = $"{descricaoTipo} (*{extensao})", Spec = $"*{extensao}" }
            };
            dialog.SetFileTypes((uint)filtros.Length, filtros);
            dialog.SetFileTypeIndex(1);

            int hr = dialog.Show(ownerHwnd);
            if (hr == ErrorCancelled)
            {
                return null;
            }

            if (hr < 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            dialog.GetResult(out IShellItem item);
            try
            {
                item.GetDisplayName(SigdnFileSysPath, out string path);
                return path;
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }

    private static string? AbrirDialogoPastaWin32(nint ownerHwnd)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialogClass();
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | FosPickFolders | FosForceFileSystem | FosPathMustExist);
            dialog.SetTitle("Selecione a pasta compartilhada do Simnac");

            int hr = dialog.Show(ownerHwnd);
            if (hr == ErrorCancelled)
            {
                return null;
            }

            if (hr < 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            dialog.GetResult(out IShellItem item);
            try
            {
                item.GetDisplayName(SigdnFileSysPath, out string path);
                return path;
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ComDlgFilterSpec
    {
        public string Name;
        public string Spec;
    }

    [ComImport]
    [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialogClass
    {
    }

    [ComImport]
    [Guid("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B")]
    private class FileSaveDialogClass
    {
    }

    [ComImport]
    [Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(nint parent);
        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray)] ComDlgFilterSpec[] rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(nint pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int alignment);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(nint pFilter);
        void GetResults(out nint ppenum);
        void GetSelectedItems(out nint ppsai);
    }

    [ComImport]
    [Guid("84bccd23-5fde-4cdb-aea4-af64b83d78ab")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileSaveDialog
    {
        [PreserveSig]
        int Show(nint parent);
        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray)] ComDlgFilterSpec[] rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(nint pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int alignment);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(nint pFilter);
        void SetSaveAsItem(IShellItem psi);
        void SetProperties(nint pStore);
        void SetCollectedProperties(nint pList, int fAppendDefault);
        void GetProperties(out nint ppStore);
        void ApplyProperties(IShellItem psi, nint pStore, nint hwnd, nint pSink);
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint pbc, ref Guid bhid, ref Guid riid, out nint ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }
}
