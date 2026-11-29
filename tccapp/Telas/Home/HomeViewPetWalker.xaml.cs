using tccapp.ViewModels;

namespace tccapp.Telas.Home;

public partial class HomeViewPetWalker : ContentPage
{
	HomeViewPetwalkerModel viewModel;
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
        await viewModel.VerificarPasseioAtivoAsync();
    }

    private async void SwitchDisponibilidade_Toggled(object sender, ToggledEventArgs e)
    {
        await viewModel.AlterarDisponibilidadeAsync(e.Value);
    }
}