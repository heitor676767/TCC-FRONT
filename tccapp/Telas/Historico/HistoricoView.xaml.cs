using tccapp.ViewModels;

namespace tccapp.Telas.Informacoes
{
    public partial class HistoricoView : ContentPage
    {
        private readonly HistoricoViewModel _viewModel;

        public HistoricoView()
        {
            InitializeComponent();
            _viewModel = new HistoricoViewModel();
            BindingContext = _viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.CarregarHistoricoAsync();
        }
    }
}