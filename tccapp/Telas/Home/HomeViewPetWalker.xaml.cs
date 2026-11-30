using tccapp.ViewModels;

namespace tccapp.Telas.Home;

public partial class HomeViewPetWalker : ContentPage
{
    HomeViewPetwalkerModel viewModel;
    private bool _sincronizandoSwitch;

    public HomeViewPetWalker()
    {
        InitializeComponent();
        viewModel = new HomeViewPetwalkerModel();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await viewModel.IniciarMapaAsync();

        _sincronizandoSwitch = true;
        try
        {
            await viewModel.SincronizarDisponibilidadeAsync();
        }
        finally
        {
            _sincronizandoSwitch = false;
        }

        await viewModel.VerificarPasseioAtivoAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        HomeViewPetwalkerModel.PararMonitoramento();
    }

    private async void SwitchDisponibilidade_Toggled(object sender, ToggledEventArgs e)
    {
        if (_sincronizandoSwitch)
            return;

        await viewModel.AlterarDisponibilidadeAsync(e.Value);
    }
}