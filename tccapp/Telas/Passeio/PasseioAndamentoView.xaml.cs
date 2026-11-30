using tccapp.ViewModels;

namespace tccapp.Telas.Passeios;

public partial class PasseioAndamentoView : ContentPage
{
    PasseioAndamentoViewModel viewModel;
    public PasseioAndamentoView()
    {
        InitializeComponent();
        viewModel = new PasseioAndamentoViewModel();
        BindingContext = viewModel;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        viewModel.Dispose();
    }

    private async void Estrela_Tapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not string param || !int.TryParse(param, out int nota))
            return;

        Label[] estrelas = { Estrela1, Estrela2, Estrela3, Estrela4, Estrela5 };

        for (int i = 0; i < estrelas.Length; i++)
        {
            var estrela = estrelas[i];
            if (i < nota)
            {
                await estrela.ScaleToAsync(1.3, 75, Easing.CubicOut);
                await estrela.ScaleToAsync(1.0, 75, Easing.CubicIn);
            }
            else
            {
                _ = estrela.ScaleToAsync(0.88, 60, Easing.CubicOut)
                    .ContinueWith(_ => MainThread.BeginInvokeOnMainThread(() => estrela.ScaleToAsync(1.0, 60, Easing.CubicIn)));
            }
        }
    }
}