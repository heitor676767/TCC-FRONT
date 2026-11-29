namespace tccapp
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            Routing.RegisterRoute("Cadastro", typeof(Telas.Cadastro.UserCadastro));
            Routing.RegisterRoute("Home", typeof(Telas.Home.HomeView));
            Routing.RegisterRoute("CadastroPet", typeof(Telas.Cadastro.CastroPet));
            Routing.RegisterRoute("InfoConta", typeof(Telas.Informacoes.InfoContaView));
            Routing.RegisterRoute("RecuperarSenha", typeof(Telas.Recuperacao.RecuperarSenhaView));
            Routing.RegisterRoute("VerificarEmail", typeof(Telas.Recuperacao.VerificarEmailView));
            Routing.RegisterRoute("Dados", typeof(Telas.Informacoes.DadosConta.DadosContaView));
            Routing.RegisterRoute("PasseioAndamento", typeof(Telas.Passeios.PasseioAndamentoView));
            Routing.RegisterRoute("HomePetwalker", typeof(Telas.Home.HomeViewPetWalker));
            Routing.RegisterRoute("Aparelhos", typeof(Telas.Informacoes.AparelhosConta.AparelhosView));
            Routing.RegisterRoute("Cartoes", typeof(Telas.Informacoes.CartoesConta.CartoesView));
            Routing.RegisterRoute("Historico", typeof(tccapp.Telas.Informacoes.HistoricoView));
        }
    }
}