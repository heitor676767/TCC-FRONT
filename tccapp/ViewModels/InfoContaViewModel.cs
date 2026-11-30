using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
using tccapp.Services.Usuarios;

namespace tccapp.ViewModels
{
    public partial class InfoContaViewModel : ObservableObject
    {

        public bool EhDono => Preferences.Get("UsuarioTipo", string.Empty) != "Petwalker";

        private string RotaHomeAtual =>
            Preferences.Get("UsuarioTipo", string.Empty) == "Petwalker"
                ? "HomePetwalker"
                : "Home";

        private readonly UsuarioService _usuarioService = new();

        // Só exibição, não editáveis por esse endpoint
        [ObservableProperty]
        private string cpf = string.Empty;

        [ObservableProperty]
        private string email = string.Empty;

        // Editáveis
        [ObservableProperty]
        private string nome = string.Empty;

        [ObservableProperty]
        private string notaMedia = "0.0";

        [ObservableProperty]
        private string telefone = string.Empty;

        [ObservableProperty]
        private string cep = string.Empty;

        [ObservableProperty]
        private string genero = string.Empty;

        [ObservableProperty]
        private bool isBusy;

        [ObservableProperty]
        private string mensagem = string.Empty;

        public InfoContaViewModel()
        {
            CarregarDoCache();
        }

        // Preenche com o que já está salvo no dispositivo (vindo do login),
        // já que ainda não existe um "GET meus dados" na API.
        private void CarregarDoCache()
        {
            Cpf = Preferences.Get("UsuarioCpf", string.Empty);
            Email = Preferences.Get("UsuarioEmail", string.Empty);
            Nome = Preferences.Get("UsuarioNome", string.Empty);
            Telefone = Preferences.Get("UsuarioTelefone", string.Empty);
            Cep = Preferences.Get("UsuarioCep", string.Empty);
            Genero = Preferences.Get("UsuarioGenero", string.Empty);
        }

        [RelayCommand]
        private async Task Atualizar()
        {
            if (string.IsNullOrWhiteSpace(Nome) || string.IsNullOrWhiteSpace(Telefone) || string.IsNullOrWhiteSpace(Cep))
            {
                Mensagem = "Nome, telefone e CEP são obrigatórios.";
                return;
            }

            try
            {
                IsBusy = true;
                Mensagem = string.Empty;

                string token = Preferences.Get("UsuarioToken", string.Empty);

                await _usuarioService.AtualizarUsuarioAsync(Nome, Telefone, Cep, Genero, token);

                // Atualiza o cache local com o que acabou de ser salvo
                Preferences.Set("UsuarioNome", Nome);
                Preferences.Set("UsuarioTelefone", Telefone);
                Preferences.Set("UsuarioCep", Cep);
                Preferences.Set("UsuarioGenero", Genero);

                Mensagem = "Dados atualizados!";
            }
            catch (System.Exception ex)
            {
                Mensagem = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task Excluir()
        {
            if (IsBusy) return;

            bool confirmar = await Shell.Current.DisplayAlertAsync(
                "Excluir conta",
                "Tem certeza que deseja excluir sua conta permanentemente?\n\n" +
                "Esta ação não pode ser desfeita e você perderá:\n" +
                "• Seus dados cadastrais e perfil;\n" +
                "• Seus pets cadastrados e avaliações;\n" +
                "• Todo o histórico de passeios;\n" +
                "• O acesso em todos os aparelhos conectados.",
                "Sim, excluir",
                "Cancelar");

            if (!confirmar) return;

            try
            {
                IsBusy = true;
                string token = Preferences.Get("UsuarioToken", string.Empty);

                await _usuarioService.ExcluirUsuarioAsync(token);

                Preferences.Clear();

                await Shell.Current.DisplayAlertAsync(
                    "Conta excluída",
                    "Sua conta e todos os dados vinculados foram removidos.",
                    "OK");

                await Shell.Current.GoToAsync("//Inicio");
            }
            catch (System.Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro ao excluir", ex.Message, "OK");
            }
            finally
            {
                IsBusy = false;
            }
        }




        public async Task CarregarNotaUsuarioAsync()
        {
            try
            {
                string cpf = Preferences.Get("UsuarioCpf", string.Empty);
                string token = Preferences.Get("UsuarioToken", string.Empty);

                if (string.IsNullOrWhiteSpace(cpf) || string.IsNullOrWhiteSpace(token))
                    return;

                double media = await _usuarioService.ObterNotaUsuarioAsync(cpf, token);
                NotaMedia = media.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                NotaMedia = "0.0";
            }
        }


        // ---------- Voltar ----------
        [RelayCommand]
        private async Task Voltar()
        {
            await Shell.Current.GoToAsync(RotaHomeAtual);
        }

        [RelayCommand]
        private async Task Home()
        {
            await Shell.Current.GoToAsync(RotaHomeAtual);
        }

        [RelayCommand]
        private async Task CadastroPet()
        {
            await Shell.Current.GoToAsync("CadastroPet");
        }


        [RelayCommand]
        private async Task InfoConta()
        {
            await Shell.Current.GoToAsync("InfoConta");
        }


        [RelayCommand]
        private async Task Dados()
        {
            await Shell.Current.GoToAsync("Dados");
        }

        [RelayCommand]
        private async Task Aparelhos()
        {
            await Shell.Current.GoToAsync("Aparelhos");
        }

        [RelayCommand]
        private async Task Cartoes()
        {
            await Shell.Current.GoToAsync("Cartoes");
        }

        [RelayCommand]
        private async Task Sair()
        {
            tccapp.ViewModels.HomeViewPetwalkerModel.PararMonitoramento();

            Preferences.Remove("UsuarioToken");
            Preferences.Remove("UsuarioCpf");
            Preferences.Remove("UsuarioTipo");

            await Shell.Current.GoToAsync("//Inicio");
        }

        [RelayCommand]
        private async Task Historico()
        {
            await Shell.Current.GoToAsync("Historico");
        }
    }
}
