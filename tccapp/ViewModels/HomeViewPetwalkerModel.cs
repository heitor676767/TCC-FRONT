using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using tccapp.Models;
using tccapp.Services;
using tccapp.Services.Passeios;
using tccapp.Services.Petwalkers;

namespace tccapp.ViewModels
{
    public partial class HomeViewPetwalkerModel : ObservableObject
    {
        public Mapsui.Map Map { get; }
        private readonly MemoryLayer _localizacaoLayer;

        [ObservableProperty] private bool disponivel;
        [ObservableProperty] private bool carregando;

        // Dados da notificação / solicitação recebida
        [ObservableProperty] private bool temSolicitacaoPendente;
        [ObservableProperty] private PasseioDto? solicitacaoAtual;
        [ObservableProperty] private string textoLocalizacao = "Localização via GPS";

        private static CancellationTokenSource? _envioCts;
        private int _ultimoIdNotificado = 0;

        public HomeViewPetwalkerModel()
        {
            Map = new Mapsui.Map();
            Map.Layers.Add(OpenStreetMap.CreateTileLayer("TCCApp"));
            Map.Widgets.Clear();

            _localizacaoLayer = new MemoryLayer
            {
                Name = "MinhaLocalizacao",
                Features = new List<IFeature>(),
                Style = new SymbolStyle
                {
                    SymbolScale = 0.8,
                    Fill = new Mapsui.Styles.Brush(Mapsui.Styles.Color.FromArgb(255, 43, 108, 176)),
                    Outline = new Mapsui.Styles.Pen(Mapsui.Styles.Color.White, 2)
                }
            };
            Map.Layers.Add(_localizacaoLayer);

            var (x, y) = SphericalMercator.FromLonLat(-46.5048505, -23.5143556);
            Map.Navigator.CenterOnAndZoomTo(new MPoint(x, y), 8);
        }

        public async Task IniciarMapaAsync()
        {
            var loc = await ObterLocalizacaoAsync() ?? new Location(-23.5143556, -46.5048505);
            AtualizarPosicaoNoMapa(loc, centralizar: true);
        }

        public async Task SincronizarDisponibilidadeAsync()
        {
            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                string cpf = Preferences.Get("UsuarioCpf", string.Empty);
                if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(cpf))
                    return;

                var service = new PetwalkerService(token);
                var perfil = await service.GetPorCpfAsync(cpf);
                if (perfil == null)
                    return;

                Disponivel = perfil.Disponibilidade;

                if (perfil.Disponibilidade)
                {
                    IniciarMonitoramento(service, token);
                }
                else
                {
                    PararMonitoramento();
                    TemSolicitacaoPendente = false;
                    SolicitacaoAtual = null;
                }
            }
            catch (Exception ex)
            {
                Diagnostico.Log(ex, "Carregar disponibilidade");
                Diagnostico.AvisarSemConexaoSeNecessario(ex);
            }
        }

        private void AtualizarPosicaoNoMapa(Location location, bool centralizar)
        {
            var (x, y) = SphericalMercator.FromLonLat(location.Longitude, location.Latitude);
            var ponto = new MPoint(x, y);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                _localizacaoLayer.Features = new List<IFeature> { new PointFeature(ponto) };
                _localizacaoLayer.DataHasChanged();

                if (centralizar)
                    Map.Navigator.CenterOnAndZoomTo(ponto, 8);
            });
        }

        private void IniciarMonitoramento(PetwalkerService walkerService, string token)
        {
            PararMonitoramento();
            _envioCts = new CancellationTokenSource();
            var ct = _envioCts.Token;
            var passeioService = new PasseioService(token);

            _ = Task.Run(async () =>
            {
                int contadorCiclos = 0;
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(6));
                try
                {
                    while (await timer.WaitForNextTickAsync(ct))
                    {
                        // Para o loop se deslogou ou trocou de conta
                        string tokenAtual = Preferences.Get("UsuarioToken", string.Empty);
                        if (string.IsNullOrWhiteSpace(tokenAtual) || tokenAtual != token)
                        {
                            PararMonitoramento();
                            break;
                        }

                        contadorCiclos++;

                        // 1. Verifica solicitações de passeio a cada 6 segundos
                        try
                        {
                            var meusPasseios = await passeioService.GetMeusAsync();
                            var pendente = meusPasseios?
                                .OrderByDescending(p => p.IdPasseio)
                                .FirstOrDefault(p => p.StatusPass == "Solicitado");

                            if (pendente != null)
                            {
                                string localFormatado = await FormatarLocalizacaoAsync(pendente);

                                await MainThread.InvokeOnMainThreadAsync(async () =>
                                {
                                    if (Preferences.Get("UsuarioToken", string.Empty) != token)
                                        return;

                                    SolicitacaoAtual = pendente;
                                    TextoLocalizacao = localFormatado;
                                    TemSolicitacaoPendente = true;

                                    if (_ultimoIdNotificado != pendente.IdPasseio
                                        && Shell.Current?.CurrentPage is tccapp.Telas.Home.HomeViewPetWalker)
                                    {
                                        _ultimoIdNotificado = pendente.IdPasseio;
                                        try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(500)); } catch { }
                                        await Shell.Current.DisplayAlertAsync(
                                            "Novo Pedido de Passeio!",
                                            $"Dono: {pendente.DonoNome}\nPet: {pendente.PetNome}\nDuração: {pendente.Duracao} min\nLocal: {localFormatado}",
                                            "Ver detalhes");
                                    }
                                });
                            }
                            else
                            {
                                MainThread.BeginInvokeOnMainThread(() =>
                                {
                                    TemSolicitacaoPendente = false;
                                    SolicitacaoAtual = null;
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            Diagnostico.Log(ex, "Polling de solicitações");
                            Diagnostico.AvisarSemConexaoSeNecessario(ex);
                        }

                        // 2. Atualiza GPS do petwalker e o pino azul no mapa a cada ~30 segundos
                        if (contadorCiclos % 5 == 0)
                        {
                            try
                            {
                                var loc = await MainThread.InvokeOnMainThreadAsync(ObterLocalizacaoAsync);
                                if (loc != null)
                                {
                                    AtualizarPosicaoNoMapa(loc, centralizar: false);
                                    await walkerService.AtualizarLocalizacaoAsync((decimal)loc.Latitude, (decimal)loc.Longitude);
                                }
                            }
                            catch (Exception ex)
                            {
                                Diagnostico.Log(ex, "Enviar GPS do petwalker");
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { }
            }, ct);
        }

        private static async Task<string> FormatarLocalizacaoAsync(PasseioDto passeio)
        {
            if (passeio.Localizacao == null)
                return "Localização não informada";

            if (!string.IsNullOrWhiteSpace(passeio.Localizacao.Numero))
                return $"{passeio.Localizacao.Numero} ({passeio.Localizacao.Cep})".TrimEnd(' ', '(', ')');

            try
            {
                var placemarks = await Geocoding.Default.GetPlacemarksAsync(
                    (double)passeio.Localizacao.Latitude,
                    (double)passeio.Localizacao.Longitude);
                var p = placemarks?.FirstOrDefault();
                if (p != null && !string.IsNullOrWhiteSpace(p.Thoroughfare))
                    return $"{p.Thoroughfare}, {p.SubThoroughfare} - {p.SubLocality}".TrimEnd(',', ' ', '-');
            }
            catch (Exception ex)
            {
                Diagnostico.Log(ex, "Geocoding do endereço");
            }

            return $"Lat: {passeio.Localizacao.Latitude:F4}, Lng: {passeio.Localizacao.Longitude:F4}";
        }

        public static void PararMonitoramento()
        {
            _envioCts?.Cancel();
            _envioCts = null;
        }

        [RelayCommand]
        private async Task AceitarSolicitacao()
        {
            if (SolicitacaoAtual == null) return;

            try
            {
                Carregando = true;
                string token = Preferences.Get("UsuarioToken", string.Empty);
                var passeioService = new PasseioService(token);

                int idAceito = SolicitacaoAtual.IdPasseio;
                await passeioService.AceitarAsync(idAceito);

                PararMonitoramento();
                TemSolicitacaoPendente = false;
                SolicitacaoAtual = null;

                await Shell.Current.GoToAsync($"PasseioAndamento?idPasseio={idAceito}");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro", ex.Message, "OK");
            }
            finally
            {
                Carregando = false;
            }
        }

        public async Task VerificarPasseioAtivoAsync(bool voltarParaHomeSeNaoHouver = false)
        {
            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                if (string.IsNullOrWhiteSpace(token))
                    return;

                var passeioService = new PasseioService(token);
                var meusPasseios = await passeioService.GetMeusAsync();

                var passeioAtivo = meusPasseios?.FirstOrDefault(p =>
                    p.StatusPass == "Aceito" || p.StatusPass == "EmAndamento");

                if (passeioAtivo != null)
                {
                    PararMonitoramento();
                    TemSolicitacaoPendente = false;
                    SolicitacaoAtual = null;

                    if (Shell.Current.CurrentPage is not tccapp.Telas.Passeios.PasseioAndamentoView)
                        await Shell.Current.GoToAsync($"PasseioAndamento?idPasseio={passeioAtivo.IdPasseio}");

                    return;
                }

                if (voltarParaHomeSeNaoHouver && Shell.Current.CurrentPage is not tccapp.Telas.Home.HomeViewPetWalker)
                {
                    await Shell.Current.GoToAsync("//HomeViewPetWalker");
                }
            }
            catch (Exception ex)
            {
                Diagnostico.Log(ex, "Verificar passeio ativo");
                Diagnostico.AvisarSemConexaoSeNecessario(ex);
            }
        }

        [RelayCommand]
        public async Task IrParaPasseioAtivo()
        {
            await VerificarPasseioAtivoAsync(voltarParaHomeSeNaoHouver: true);
        }

        [RelayCommand]
        private async Task RecusarSolicitacao()
        {
            if (SolicitacaoAtual == null) return;

            try
            {
                Carregando = true;
                string token = Preferences.Get("UsuarioToken", string.Empty);
                var passeioService = new PasseioService(token);

                await passeioService.RecusarAsync(SolicitacaoAtual.IdPasseio);

                TemSolicitacaoPendente = false;
                SolicitacaoAtual = null;
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro", ex.Message, "OK");
            }
            finally
            {
                Carregando = false;
            }
        }

        public async Task AlterarDisponibilidadeAsync(bool novoStatus)
        {
            try
            {
                Carregando = true;

                string token = Preferences.Get("UsuarioToken", string.Empty);
                if (string.IsNullOrWhiteSpace(token))
                {
                    await Shell.Current.DisplayAlertAsync("Erro", "Usuário não autenticado.", "OK");
                    return;
                }

                var service = new PetwalkerService(token);

                if (novoStatus)
                {
                    var localizacao = await ObterLocalizacaoAsync();
                    if (localizacao == null)
                    {
                        await Shell.Current.DisplayAlertAsync("Localização",
                            "Não foi possível obter sua posição. Verifique o GPS e a permissão de localização.", "OK");
                        Disponivel = false;
                        return;
                    }

                    AtualizarPosicaoNoMapa(localizacao, centralizar: true);
                    await service.AtualizarLocalizacaoAsync(
                        (decimal)localizacao.Latitude,
                        (decimal)localizacao.Longitude);
                }

                bool resultado = await service.AtualizarDisponibilidadeAsync(novoStatus);
                Disponivel = resultado;

                if (resultado)
                {
                    IniciarMonitoramento(service, token);
                }
                else
                {
                    PararMonitoramento();
                    TemSolicitacaoPendente = false;
                    SolicitacaoAtual = null;
                }
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro", ex.Message, "OK");
            }
            finally
            {
                Carregando = false;
            }
        }

        private static async Task<Location?> ObterLocalizacaoAsync()
        {
            try
            {
                var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                if (status != PermissionStatus.Granted)
                    return new Location(-23.5143556, -46.5048505);

                var loc = await Geolocation.Default.GetLastKnownLocationAsync()
                    ?? await Geolocation.Default.GetLocationAsync(
                        new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(5)));

                return loc ?? new Location(-23.5143556, -46.5048505);
            }
            catch
            {
                return new Location(-23.5143556, -46.5048505);
            }
        }

        [RelayCommand]
        private async Task Historico()
        {
            await Shell.Current.GoToAsync("Historico");
        }

        [RelayCommand]
        private async Task InfoConta()
        {
            await Shell.Current.GoToAsync("InfoConta");
        }
    }
}