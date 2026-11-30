using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using tccapp.Services.Usuarios;

namespace tccapp.ViewModels
{
    [QueryProperty(nameof(Email), "email")]
    public partial class RecuperarSenhaViewModel : ObservableObject
    {
        private readonly UsuarioService _usuarioService = new();

        [ObservableProperty]
        private string email = string.Empty;

        [ObservableProperty]
        private string code = string.Empty;

        [ObservableProperty]
        private string novaSenha = string.Empty;

        [ObservableProperty]
        private string confirmarSenha = string.Empty;

        [ObservableProperty]
        private string errorMessage = string.Empty;

        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

        partial void OnErrorMessageChanged(string value)
        {
            OnPropertyChanged(nameof(HasError));
        }

        private async Task MostrarErro(string mensagem)
        {
            ErrorMessage = mensagem;
            await Task.Delay(3000);
            ErrorMessage = string.Empty;
        }

        [RelayCommand]
        private async Task Alterar()
        {
            if (string.IsNullOrWhiteSpace(Code) || Code.Length != 6)
            {
                await MostrarErro("Digite o código de 6 dígitos.");
                return;
            }

            if (string.IsNullOrWhiteSpace(NovaSenha))
            {
                await MostrarErro("Digite a nova senha.");
                return;
            }

            if (NovaSenha != ConfirmarSenha)
            {
                await MostrarErro("As senhas não coincidem.");
                return;
            }

            try
            {
                await _usuarioService.RedefinirSenhaAsync(Email, Code, NovaSenha);

                await Shell.Current.DisplayAlertAsync("Sucesso", "Senha alterada com sucesso!", "OK");
                await Shell.Current.GoToAsync("//Inicio");
            }
            catch (Exception ex)
            {
                await MostrarErro(ex.Message);
            }
        }
    }
}