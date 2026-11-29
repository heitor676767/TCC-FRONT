using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;
using tccapp.Models;
using tccapp.Services.Passeios;

namespace tccapp.ViewModels
{
    public partial class HistoricoViewModel : ObservableObject
    {
        private readonly CultureInfo _culturaPt = new("pt-BR");
        private List<HistoricoItemViewModel> _todosPasseios = new();
        private DateTime _mesAtualCalendario = new(DateTime.Now.Year, DateTime.Now.Month, 1);

        [ObservableProperty] private ObservableCollection<CalendarioDiaViewModel> diasCalendario = new();
        [ObservableProperty] private ObservableCollection<HistoricoItemViewModel> passeiosFiltrados = new();

        [ObservableProperty] private string mesSelecionadoTexto = string.Empty;
        [ObservableProperty] private string anoSelecionadoTexto = string.Empty;
        [ObservableProperty] private string textoBusca = string.Empty;
        [ObservableProperty] private bool carregando;
        [ObservableProperty] private bool temFiltroData;
        [ObservableProperty] private string textoFiltroData = "Exibindo todos os passeios";

        [ObservableProperty] private DateTime? dataInicioFiltro;
        [ObservableProperty] private DateTime? dataFimFiltro;

        public HistoricoViewModel()
        {
            AtualizarCabecalhoCalendario();
            GerarGradeCalendario();
        }

        partial void OnTextoBuscaChanged(string value) => AplicarFiltros();

        public async Task CarregarHistoricoAsync()
        {
            try
            {
                Carregando = true;
                string token = Preferences.Get("UsuarioToken", string.Empty);
                bool ehPetwalker = Preferences.Get("UsuarioTipo", string.Empty) == "Petwalker";

                var passeioService = new PasseioService(token);
                var listaApi = await passeioService.GetMeusAsync();

                _todosPasseios.Clear();

                if (listaApi != null)
                {
                    var realizados = listaApi
                        .Where(p => p.StatusPass == "Finalizado" || p.StatusPass == "Cancelado")
                        .OrderByDescending(p => p.DataInicio ?? p.DataPass);

                    foreach (var p in realizados)
                    {
                        DateTime dataRef = NormalizarData(p.DataInicio ?? p.DataPass);

                        string modalidade = p.Duracao switch
                        {
                            <= 20 => "Rápido",
                            <= 45 => "Intermediário",
                            _ => "Longo"
                        };

                        string nomePessoa = ehPetwalker ? p.DonoNome : p.PetwalkerNome;
                        string subtitulo = p.StatusPass == "Cancelado"
                            ? $"Cancelado • Pet: {p.PetNome}"
                            : $"{dataRef:dd/MM/yyyy} • Pet: {p.PetNome} ({p.Duracao} min)";

                        decimal valorCalculado = p.StatusPass == "Cancelado"
                            ? 0m
                            : Math.Round(p.Duracao * 0.80m, 2);

                        _todosPasseios.Add(new HistoricoItemViewModel
                        {
                            IdPasseio = p.IdPasseio,
                            NomeExibicao = string.IsNullOrWhiteSpace(nomePessoa) ? "Passeio" : nomePessoa,
                            Descricao = subtitulo,
                            Modalidade = modalidade,
                            ValorTexto = valorCalculado.ToString("0.00"),
                            DataPasseio = dataRef.Date
                        });
                    }
                }

                AplicarFiltros();
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Histórico", $"Erro ao carregar: {ex.Message}", "OK");
            }
            finally
            {
                Carregando = false;
            }
        }

        private static DateTime NormalizarData(DateTime? dataApi)
        {
            if (dataApi == null) return DateTime.Now;

            DateTime utc = dataApi.Value.Kind == DateTimeKind.Local
                ? dataApi.Value.ToUniversalTime()
                : DateTime.SpecifyKind(dataApi.Value, DateTimeKind.Utc);

            return utc.ToLocalTime();
        }

        [RelayCommand]
        private async Task Home()
        {
            string rotaHome = Preferences.Get("UsuarioTipo", string.Empty) == "Petwalker"
                ? "HomePetwalker"
                : "Home";
            await Shell.Current.GoToAsync(rotaHome);
        }

        [RelayCommand]
        private async Task CadastroPet() => await Shell.Current.GoToAsync("CadastroPet");

        [RelayCommand]
        private async Task InfoConta() => await Shell.Current.GoToAsync("InfoConta");

        [RelayCommand]
        private void MesAnterior()
        {
            _mesAtualCalendario = _mesAtualCalendario.AddMonths(-1);
            AtualizarCabecalhoCalendario();
            GerarGradeCalendario();
        }

        [RelayCommand]
        private void ProximoMes()
        {
            _mesAtualCalendario = _mesAtualCalendario.AddMonths(1);
            AtualizarCabecalhoCalendario();
            GerarGradeCalendario();
        }

        [RelayCommand]
        private async Task SelecionarMesDropdown()
        {
            string[] meses = { "Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez" };
            string escolha = await Shell.Current.DisplayActionSheetAsync("Selecione o mês", "Cancelar", null, meses);
            int idx = Array.IndexOf(meses, escolha);
            if (idx >= 0)
            {
                _mesAtualCalendario = new DateTime(_mesAtualCalendario.Year, idx + 1, 1);
                AtualizarCabecalhoCalendario();
                GerarGradeCalendario();
            }
        }

        [RelayCommand]
        private async Task SelecionarAnoDropdown()
        {
            int anoAtual = DateTime.Now.Year;
            string[] anos = { (anoAtual - 1).ToString(), anoAtual.ToString(), (anoAtual + 1).ToString() };
            string escolha = await Shell.Current.DisplayActionSheetAsync("Selecione o ano", "Cancelar", null, anos);
            if (int.TryParse(escolha, out int anoEscolhido))
            {
                _mesAtualCalendario = new DateTime(anoEscolhido, _mesAtualCalendario.Month, 1);
                AtualizarCabecalhoCalendario();
                GerarGradeCalendario();
            }
        }

        [RelayCommand]
        private void SelecionarDia(CalendarioDiaViewModel diaItem)
        {
            if (diaItem == null) return;

            DateTime clicada = diaItem.Data.Date;

            if (DataInicioFiltro == null || (DataInicioFiltro != null && DataFimFiltro != null))
            {
                DataInicioFiltro = clicada;
                DataFimFiltro = null;
            }
            else if (clicada == DataInicioFiltro.Value)
            {
                LimparFiltroData();
                return;
            }
            else if (clicada < DataInicioFiltro.Value)
            {
                DataFimFiltro = DataInicioFiltro;
                DataInicioFiltro = clicada;
            }
            else
            {
                DataFimFiltro = clicada;
            }

            if (!diaItem.EhMesAtual)
            {
                _mesAtualCalendario = new DateTime(clicada.Year, clicada.Month, 1);
                AtualizarCabecalhoCalendario();
            }

            GerarGradeCalendario();
            AplicarFiltros();
        }

        [RelayCommand]
        private void LimparFiltroData()
        {
            DataInicioFiltro = null;
            DataFimFiltro = null;
            GerarGradeCalendario();
            AplicarFiltros();
        }

        [RelayCommand]
        private async Task Voltar() => await Shell.Current.GoToAsync("..");

        private void AtualizarCabecalhoCalendario()
        {
            string mesAbrev = _culturaPt.DateTimeFormat.GetAbbreviatedMonthName(_mesAtualCalendario.Month).Replace(".", "");
            MesSelecionadoTexto = char.ToUpper(mesAbrev[0]) + mesAbrev[1..];
            AnoSelecionadoTexto = _mesAtualCalendario.Year.ToString();
        }

        private void GerarGradeCalendario()
        {
            var lista = new ObservableCollection<CalendarioDiaViewModel>();
            DateTime primeiroDiaMes = new(_mesAtualCalendario.Year, _mesAtualCalendario.Month, 1);
            int diaSemanaInicio = (int)primeiroDiaMes.DayOfWeek;
            DateTime dataGrade = primeiroDiaMes.AddDays(-diaSemanaInicio);

            int totalCelulas = (diaSemanaInicio + DateTime.DaysInMonth(_mesAtualCalendario.Year, _mesAtualCalendario.Month)) > 35 ? 42 : 35;

            for (int i = 0; i < totalCelulas; i++)
            {
                DateTime dataAtual = dataGrade.AddDays(i).Date;
                bool ehMesAtual = dataAtual.Month == _mesAtualCalendario.Month;

                bool ehExtremidade = (DataInicioFiltro.HasValue && dataAtual == DataInicioFiltro.Value) ||
                                     (DataFimFiltro.HasValue && dataAtual == DataFimFiltro.Value);

                bool estaNoMeio = DataInicioFiltro.HasValue && DataFimFiltro.HasValue &&
                                  dataAtual > DataInicioFiltro.Value && dataAtual < DataFimFiltro.Value;

                lista.Add(new CalendarioDiaViewModel
                {
                    Data = dataAtual,
                    NumeroTexto = dataAtual.Day.ToString(),
                    EhMesAtual = ehMesAtual,
                    CorFundo = ehExtremidade ? Color.FromArgb("#212121") : estaNoMeio ? Color.FromArgb("#E5E7EB") : Colors.Transparent,
                    CorTexto = ehExtremidade ? Colors.White : ehMesAtual ? Color.FromArgb("#212121") : Color.FromArgb("#BDBDBD"),
                    Negrito = ehExtremidade
                });
            }

            DiasCalendario = lista;
        }

        private void AplicarFiltros()
        {
            IEnumerable<HistoricoItemViewModel> query = _todosPasseios;

            if (DataInicioFiltro.HasValue && DataFimFiltro.HasValue)
            {
                query = query.Where(p => p.DataPasseio >= DataInicioFiltro.Value && p.DataPasseio <= DataFimFiltro.Value);
                TemFiltroData = true;
                TextoFiltroData = $"De {DataInicioFiltro.Value:dd/MM} até {DataFimFiltro.Value:dd/MM}";
            }
            else if (DataInicioFiltro.HasValue)
            {
                query = query.Where(p => p.DataPasseio == DataInicioFiltro.Value);
                TemFiltroData = true;
                TextoFiltroData = $"Dia {DataInicioFiltro.Value:dd/MM/yyyy} (selecione outro dia para intervalo)";
            }
            else
            {
                TemFiltroData = false;
                TextoFiltroData = "Exibindo todos os passeios";
            }

            if (!string.IsNullOrWhiteSpace(TextoBusca))
            {
                string termo = TextoBusca.Trim();
                query = query.Where(p =>
                    p.NomeExibicao.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                    p.Modalidade.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                    p.Descricao.Contains(termo, StringComparison.OrdinalIgnoreCase));
            }

            PasseiosFiltrados = new ObservableCollection<HistoricoItemViewModel>(query);
        }
    }

}