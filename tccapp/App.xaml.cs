using Microsoft.Extensions.DependencyInjection;

namespace tccapp
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();


        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            // Acorda a API e o banco (Azure) enquanto o usuário ainda está na tela inicial.
            _ = global::tccapp.Services.Request.AquecerServidorAsync();

            return new Window(new AppShell());
        }
    }
}