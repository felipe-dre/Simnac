using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Simnac.App.ViewModels;

namespace Simnac.App.Views;

public sealed partial class CachePage : Page
{
    private CancellationTokenSource? _buscaDebounceCts;
    private string? _colunaArrastando;
    private double _ultimoX;

    public CacheViewModel ViewModel { get; } = new();

    public CachePage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.CarregarAsync();
    }

    private async void Filtro_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ViewModel.CarregarAsync();
        }
    }

    private async void Busca_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _buscaDebounceCts?.Cancel();
        _buscaDebounceCts?.Dispose();
        _buscaDebounceCts = new CancellationTokenSource();
        CancellationToken ct = _buscaDebounceCts.Token;

        try
        {
            await Task.Delay(250, ct);
            await ViewModel.CarregarAsync();
        }
        catch (OperationCanceledException)
        {
            // Ignora digitação intermediária.
        }
    }

    private void Divisor_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }

    private void Divisor_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_colunaArrastando is null)
        {
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
        }
    }

    private void Divisor_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string coluna)
        {
            _colunaArrastando = coluna;
            _ultimoX = e.GetCurrentPoint(this).Position.X;
            el.CapturePointer(e.Pointer);
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
            e.Handled = true;
        }
    }

    private void Divisor_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_colunaArrastando is null)
        {
            return;
        }

        double atualX = e.GetCurrentPoint(this).Position.X;
        double delta = atualX - _ultimoX;
        _ultimoX = atualX;

        if (Math.Abs(delta) > 0.1)
        {
            ViewModel.Colunas.Ajustar(_colunaArrastando, delta);
        }

        e.Handled = true;
    }

    private void Divisor_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement el && _colunaArrastando is not null)
        {
            el.ReleasePointerCapture(e.Pointer);
            _colunaArrastando = null;
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
            e.Handled = true;
        }
    }
}
