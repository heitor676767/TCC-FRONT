using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using Microsoft.Maui.Devices.Sensors;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using tccapp.Models;
using tccapp.Services;
using tccapp.Services.Passeios;
using tccapp.Services.Pets;
using tccapp.Services.Petshops;
using tccapp.Services.Petwalkers;
using tccapp.Services.Usuarios;

namespace tccapp.ViewModels
{
    public partial class HomeViewModel : ObservableObject
    {
        private readonly PetShopService _petShopService = new();
        public Mapsui.Map Map { get; }

        private readonly MemoryLayer _localizacaoLayer;
        private readonly MemoryLayer _petwalkersLayer;
        private readonly MemoryLayer _petshopsLayer;
        private int _ultimoPasseioRedirecionadoId = 0;

        // Localização mais recente conhecida do usuário — usada tanto pra buscar
        // petwalkers por perto quanto pra enviar junto da solicitação de passeio.
        private double? _minhaLatitude;
        private double? _minhaLongitude;

        private DateTime _ultimoEnvioPosicao = DateTime.MinValue;
        private CancellationTokenSource? _atualizacaoCts;

        [ObservableProperty]
        private ObservableCollection<PetwalkerPerfil> petwalkers = new();

        [ObservableProperty]
        private bool carregandoPetwalkers;

        [ObservableProperty]
        private bool menuPetsAberto;

        [ObservableProperty]
        private ObservableCollection<Pet> meusPets = new();

        public HomeViewModel()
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

            _petwalkersLayer = new MemoryLayer
            {
                Name = "Petwalkers",
                Features = new List<IFeature>(),
                Style = new SymbolStyle
                {
                    SymbolScale = 0.8,
                    Fill = new Mapsui.Styles.Brush(
                        Mapsui.Styles.Color.FromArgb(255, 220, 38, 127)),
                    Outline = new Mapsui.Styles.Pen(
                        Mapsui.Styles.Color.White, 2)
                }
            };

            Map.Layers.Add(_petwalkersLayer);

            _petshopsLayer = new MemoryLayer
            {
                Name = "Petshops",
                Features = new List<IFeature>(),
                Style = new SymbolStyle
                {
                    SymbolScale = 0.8,
                    Fill = new Mapsui.Styles.Brush(Mapsui.Styles.Color.FromArgb(255, 255, 140, 0)), // laranja
                    Outline = new Mapsui.Styles.Pen(Mapsui.Styles.Color.White, 2)
                }
            };
            Map.Layers.Add(_petshopsLayer);

            // posição inicial enquanto o GPS não responde
            var (x, y) = SphericalMercator.FromLonLat(-46.5961203, -23.5189015);
            Map.Navigator.CenterOnAndZoomTo(new MPoint(x, y), 10);
        }

        [RelayCommand]
        private async Task AbrirMenuPets()
        {
            MenuPetsAberto = true;
            await CarregarMeusPetsAsync();
        }

        [RelayCommand]
        private void FecharMenuPets()
        {
            MenuPetsAberto = false;
        }

        private async Task CarregarMeusPetsAsync()
        {
            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                string cpfDono = Preferences.Get("UsuarioCpf", string.Empty);

                var petService = new PetService(token);
                var pets = await petService.GetMeusPetsAsync(cpfDono);

                MeusPets.Clear();
                if (pets != null)
                {
                    foreach (var pet in pets)
                        MeusPets.Add(pet);
                }
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Pets", $"Não foi possível carregar seus pets: {ex.Message}", "Ok");
            }
        }

        private async Task CarregarPetshopsAsync(double lat, double lng)
        {
            try
            {
                var service = new PetShopService();
                var petshops = await service.BuscarProximosAsync(lat, lng, raioMetros: 2500);

                var features = new List<IFeature>();
                foreach (var p in petshops)
                {
                    var (x, y) = SphericalMercator.FromLonLat(p.Longitude, p.Latitude);
                    var feature = new PointFeature(new MPoint(x, y));
                    feature["Nome"] = p.Nome;
                    feature["Endereco"] = p.Endereco;
                    feature["DistanciaKm"] = p.DistanciaKm;
                    feature["Latitude"] = p.Latitude;
                    feature["Longitude"] = p.Longitude;

                    features.Add(feature);
                }

                _petshopsLayer.Features = features;
                _petshopsLayer.DataHasChanged();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Petshops: {ex.Message}");
            }
        }

        public async Task IniciarRastreamentoAsync()
        {
            try
            {
                Location? localizacao = null;

                try
                {
                    var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

                    Geolocation.Default.LocationChanged -= OnLocationChanged;
                    Geolocation.Default.LocationChanged += OnLocationChanged;

                    if (!Geolocation.Default.IsListeningForeground)
                    {
                        var request = new GeolocationListeningRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(3));
                        await Geolocation.Default.StartListeningForegroundAsync(request);
                    }

                    localizacao = await Geolocation.Default.GetLastKnownLocationAsync()
                        ?? await Geolocation.Default.GetLocationAsync(
                            new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(5)));
                }
                catch (Exception ex)
                {
                    // PC desktop sem GPS/Wi-Fi: ignora a falha de hardware e usa o fallback abaixo
                    Diagnostico.Log(ex, "Localização do dono");
                }

                if (localizacao == null)
                {
                    // Coordenada padrão para testes no PC
                    localizacao = new Location(-23.5143556, -46.5048505);
                }

                AtualizarPosicaoNoMapa(localizacao, centralizar: true);

                // Só busca a lista de petwalkers na primeira vez que a posição é obtida,
                // pra não ficar chamando a API a cada atualização de GPS.
                await CarregarPetwalkersAsync(localizacao.Latitude, localizacao.Longitude);
                IniciarAtualizacaoPetwalkers();
                _ = CarregarPetshopsAsync(localizacao.Latitude, localizacao.Longitude);

                // Se quem logou é (ou também é) petwalker, já manda a posição atual pra API,
                // igual ao usuário comum — sem precisar de nenhuma tela/botão separado.
                await AtualizarMinhaLocalizacaoDePetwalkerAsync(localizacao.Latitude, localizacao.Longitude);
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro de localização", ex.Message, "Ok");
            }
        }

        private void OnLocationChanged(object sender, GeolocationLocationChangedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() => AtualizarPosicaoNoMapa(e.Location, centralizar: false));

            // Envia a posição pra API no máximo a cada 30 s (só vale pra quem é petwalker)
            if (DateTime.UtcNow - _ultimoEnvioPosicao > TimeSpan.FromSeconds(30))
            {
                _ultimoEnvioPosicao = DateTime.UtcNow;
                _ = AtualizarMinhaLocalizacaoDePetwalkerAsync(e.Location.Latitude, e.Location.Longitude);
            }
        }

        private void AtualizarPosicaoNoMapa(Location location, bool centralizar)
        {
            _minhaLatitude = location.Latitude;
            _minhaLongitude = location.Longitude;

            var (x, y) = SphericalMercator.FromLonLat(location.Longitude, location.Latitude);
            var ponto = new MPoint(x, y);

            _localizacaoLayer.Features = new List<IFeature> { new PointFeature(ponto) };
            _localizacaoLayer.DataHasChanged();

            if (centralizar)
                Map.Navigator.CenterOnAndZoomTo(ponto, 3);
        }

        public void PararRastreamento()
        {
            _atualizacaoCts?.Cancel();
            _atualizacaoCts = null;

            if (Geolocation.Default.IsListeningForeground)
                Geolocation.Default.StopListeningForeground();

            Geolocation.Default.LocationChanged -= OnLocationChanged;
        }

        private async Task AtualizarMinhaLocalizacaoDePetwalkerAsync(double lat, double lng)
        {
            string tipoUsuario = Preferences.Get("UsuarioTipo", string.Empty);
            bool ehPetwalker = tipoUsuario == "Petwalker";

            if (!ehPetwalker)
                return;

            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                var petwalkerService = new PetwalkerService(token);
                await petwalkerService.AtualizarLocalizacaoAsync((decimal)lat, (decimal)lng);
            }
            catch (Exception ex)
            {
                // Silencioso de propósito: isso não pode travar a tela de quem é só Dono,
                // nem incomodar o petwalker toda vez que abre o app por causa de rede instável.
                Diagnostico.Log(ex, "Atualizar localização do petwalker");
            }
        }

        private async Task CarregarPetwalkersAsync(double lat, double lng)
        {
            try
            {
                CarregandoPetwalkers = true;

                string token = Preferences.Get("UsuarioToken", string.Empty);
                var petwalkerService = new PetwalkerService(token);

                var resultado = await petwalkerService.GetDisponiveisAsync(lat, lng, raioKm: 10);
                Petwalkers.Clear();
                if (resultado != null)
                {
                    foreach (var walker in resultado)
                    {
                        Petwalkers.Add(walker);
                    }
                }

                AtualizarPetwalkersNoMapa(resultado);
            }
            catch (Exception ex)
            {
                // Não interrompe o uso do mapa por causa disso, só avisa.
                await Shell.Current.DisplayAlertAsync("Petwalkers", $"Não foi possível carregar a lista: {ex.Message}", "Ok");
            }
            finally
            {
                CarregandoPetwalkers = false;
            }
        }

        private void IniciarAtualizacaoPetwalkers()
        {
            _atualizacaoCts?.Cancel();
            _atualizacaoCts = new CancellationTokenSource();
            var ct = _atualizacaoCts.Token;

            _ = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
                try
                {
                    while (await timer.WaitForNextTickAsync(ct))
                    {
                        string token = Preferences.Get("UsuarioToken", string.Empty);

                        try
                        {
                            var passeioService = new PasseioService(token);
                            var meusPasseios = await passeioService.GetMeusAsync();
                            var passeioAtivo = meusPasseios?
                                .OrderByDescending(p => p.IdPasseio)
                                .FirstOrDefault(p => p.StatusPass == "Aceito" || p.StatusPass == "EmAndamento");

                            if (passeioAtivo != null && passeioAtivo.IdPasseio != _ultimoPasseioRedirecionadoId)
                            {
                                _ultimoPasseioRedirecionadoId = passeioAtivo.IdPasseio;
                                MainThread.BeginInvokeOnMainThread(async () =>
                                {
                                    await Shell.Current.GoToAsync($"PasseioAndamento?idPasseio={passeioAtivo.IdPasseio}");
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            Diagnostico.Log(ex, "Polling passeio ativo");
                            Diagnostico.AvisarSemConexaoSeNecessario(ex);
                        }

                        if (_minhaLatitude == null || _minhaLongitude == null)
                            continue;

                        try
                        {
                            var service = new PetwalkerService(token);
                            var resultado = await service.GetDisponiveisAsync(
                                _minhaLatitude.Value, _minhaLongitude.Value, raioKm: 10);

                            if (resultado != null)
                            {
                                MainThread.BeginInvokeOnMainThread(() =>
                                {
                                    Petwalkers.Clear();
                                    foreach (var walker in resultado)
                                        Petwalkers.Add(walker);

                                    AtualizarPetwalkersNoMapa(resultado);
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Atualização petwalkers: {ex.Message}");
                            Diagnostico.AvisarSemConexaoSeNecessario(ex);
                        }
                    }
                }
                catch (OperationCanceledException) { }
            }, ct);
        }

        [RelayCommand]
        public async Task IrParaPasseioAtivo()
        {
            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                if (string.IsNullOrWhiteSpace(token))
                    return;

                var passeioService = new PasseioService(token);
                var meusPasseios = await passeioService.GetMeusAsync();
                var passeioAtivo = meusPasseios?
                    .OrderByDescending(p => p.IdPasseio)
                    .FirstOrDefault(p => p.StatusPass == "Aceito" || p.StatusPass == "EmAndamento");

                if (passeioAtivo != null)
                {
                    PararRastreamento();
                    if (Shell.Current.CurrentPage is not tccapp.Telas.Passeios.PasseioAndamentoView)
                        await Shell.Current.GoToAsync($"PasseioAndamento?idPasseio={passeioAtivo.IdPasseio}");

                    return;
                }

                // Sem passeio ativo: se não estiver na Home do Dono, volta para ela
                if (Shell.Current.CurrentPage is not tccapp.Telas.Home.HomeView)
                {
                    await Shell.Current.GoToAsync("Home");
                }
            }
            catch (Exception ex)
            {
                Diagnostico.Log(ex, "Ir para passeio ativo");
                Diagnostico.AvisarSemConexaoSeNecessario(ex);
            }
        }

        [RelayCommand]
        private async Task Contratar(PetwalkerPerfil petwalker)
        {
            if (petwalker == null)
                return;

            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                string cpfDono = Preferences.Get("UsuarioCpf", string.Empty);

                var petService = new PetService(token);
                var meusPets = await petService.GetMeusPetsAsync(cpfDono);

                if (meusPets == null || !meusPets.Any())
                {
                    await Shell.Current.DisplayAlertAsync(
                        "Cadastre um pet",
                        "Você precisa cadastrar pelo menos um pet antes de contratar um passeio.",
                        "Ok");
                    return;
                }

                // 1 escolhe um pet (se tiver +1)
                Pet petSelecionado = meusPets.First();
                if (meusPets.Count > 1)
                {
                    string[] nomesPets = meusPets.Select(p => p.Nome).ToArray();
                    string escolhaPet = await Shell.Current.DisplayActionSheetAsync(
                        "Qual pet vai passear?",
                        "Cancelar",
                        null,
                        nomesPets);

                    if (string.IsNullOrEmpty(escolhaPet) || escolhaPet == "Cancelar")
                        return;

                    petSelecionado = meusPets.First(p => p.Nome == escolhaPet);
                }

                // 2 Escolher a duracao
                string escolhaTempo = await Shell.Current.DisplayActionSheetAsync(
                    $"Duração do passeio com {petwalker.Nome}",
                    "Cancelar",
                    null,
                    "15 minutos",
                    "30 minutos",
                    "60 minutos");

                if (string.IsNullOrEmpty(escolhaTempo) || escolhaTempo == "Cancelar")
                    return;

                int duracaoMinutos = escolhaTempo switch
                {
                    "15 minutos" => 15,
                    "30 minutos" => 30,
                    "60 minutos" => 60,
                    _ => 30
                };

                var cartoesService = new tccapp.Services.Carteiras.CartoesService(token);
                var cartoes = await cartoesService.ListarCartoesAsync();

                if (cartoes == null || !cartoes.Any())
                {
                    await Shell.Current.DisplayAlertAsync(
                        "Cadastre um cartão",
                        "Cadastre um cartão na sua conta antes de solicitar um passeio.",
                        "Ok");
                    return;
                }

                string[] opcoesCartao = cartoes
                    .Select(c => $"{c.Bandeira} •••• {c.UltimosDigitos} ({c.Tipo})")
                    .ToArray();

                string escolhaCartao = await Shell.Current.DisplayActionSheetAsync(
                    "Selecione o cartão para pagamento",
                    "Cancelar",
                    null,
                    opcoesCartao);

                if (string.IsNullOrEmpty(escolhaCartao) || escolhaCartao == "Cancelar")
                    return;

                var cartaoEscolhido = cartoes[Array.IndexOf(opcoesCartao, escolhaCartao)];
                decimal estimativaMaxima = duracaoMinutos * 0.80m;

                bool confirmarCobrança = await Shell.Current.DisplayAlertAsync(
                    "Estimativa do passeio",
                    $"Cartão: {cartaoEscolhido.Bandeira} •••• {cartaoEscolhido.UltimosDigitos}\n" +
                    $"Valor por minuto: R$ 0,80\n" +
                    $"Estimativa máxima ({duracaoMinutos} min): R$ {estimativaMaxima:F2}\n\n" +
                    "A cobrança ocorre após a entrega do pet (mínimo de 1/3 do tempo e 500m percorridos).",
                    "Confirmar pedido",
                    "Cancelar");

                if (!confirmarCobrança)
                    return;

                Preferences.Set($"CartaoPasseio_{petSelecionado.Rga}", $"{cartaoEscolhido.Bandeira} •••• {cartaoEscolhido.UltimosDigitos}");

                if (_minhaLatitude == null || _minhaLongitude == null)
                {
                    await Shell.Current.DisplayAlertAsync("Localização", "Aguarde a localização carregar e tente de novo.", "Ok");
                    return;
                }


                // 3 tenta pegar o cep e numero atuas do dono ppara o petwalker ver o cara no mapa, pelo geocoding, mt foda, transforma latitude e longitude em CEP
                string cepAtual = string.Empty;
                string numeroAtual = string.Empty;
                try
                {
                    var placemarks = await Geocoding.Default.GetPlacemarksAsync(_minhaLatitude.Value, _minhaLongitude.Value);
                    var place = placemarks?.FirstOrDefault();
                    if (place != null)
                    {
                        cepAtual = place.PostalCode ?? string.Empty;
                        numeroAtual = !string.IsNullOrWhiteSpace(place.Thoroughfare)
                            ? $"{place.Thoroughfare}, {place.SubThoroughfare}".TrimEnd(',', ' ')
                            : string.Empty;
                    }
                }
                catch (Exception ex)
                {
                    // segue mesmo sem geocoding
                    Diagnostico.Log(ex, "Geocoding do pedido");
                }

                var passeioService = new PasseioService(token);
                await passeioService.SolicitarAsync(
                    rga: petSelecionado.Rga,
                    cpfPetwalker: petwalker.Cpf,
                    duracao: duracaoMinutos,
                    latitude: (decimal)_minhaLatitude.Value,
                    longitude: (decimal)_minhaLongitude.Value,
                    cep: cepAtual,
                    numero: numeroAtual);

                await Shell.Current.DisplayAlertAsync(
                    "Solicitado!",
                    $"Passeio de {duracaoMinutos} min com {petwalker.Nome} solicitado para {petSelecionado.Nome}. Aguardando confirmação.",
                    "Ok");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro ao contratar", ex.Message, "Ok");
            }
        }

        private void AtualizarPetwalkersNoMapa(IEnumerable<PetwalkerPerfil> petwalkers)
        {
            var features = new List<IFeature>();

            foreach (var petwalker in petwalkers)
            {
                if (!petwalker.Latitude.HasValue || !petwalker.Longitude.HasValue)
                    continue;

                var (x, y) = SphericalMercator.FromLonLat(
                    (double)petwalker.Longitude.Value,
                    (double)petwalker.Latitude.Value);

                var feature = new PointFeature(new MPoint(x, y));

                // Guarda o CPF no Feature para conseguirmos identificar
                // qual Petwalker foi clicado depois.
                feature["Cpf"] = petwalker.Cpf;
                feature["Nome"] = petwalker.Nome;

                features.Add(feature);
            }

            _petwalkersLayer.Features = features;
            _petwalkersLayer.DataHasChanged();
        }

        [RelayCommand]
        private async Task CadastroPet()
        {
            await Shell.Current.GoToAsync("CadastroPet");
        }

        [RelayCommand]
        private async Task Home()
        {
            await Shell.Current.GoToAsync("Home");
        }

        [RelayCommand]
        private async Task InfoConta()
        {   
            await Shell.Current.GoToAsync("InfoConta");
        }
        [RelayCommand]
        private async Task Historico()
        {
            await Shell.Current.GoToAsync("Historico");
        }

        [RelayCommand]
        private async Task VerAvaliacoes(PetwalkerPerfil petwalker)
        {
            if (petwalker == null)
                return;

            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                var service = new tccapp.Services.Avaliacaoes.tccapp.Services.Avaliacoes.AvaliacaoService(token);
                var avaliacoes = await service.GetAvaliacoesPorPetwalkerAsync(petwalker.Cpf);

                if (avaliacoes == null || avaliacoes.Count == 0)
                {
                    await Shell.Current.DisplayAlertAsync(
                        petwalker.Nome,
                        "Este petwalker ainda não possui avaliações.",
                        "OK");
                    return;
                }

                string resumo = string.Join("\n\n", avaliacoes.Select(a =>
                    $"★ {a.Nota:0.0} ({a.DataPublicacao:dd/MM/yyyy})\n{(string.IsNullOrWhiteSpace(a.Comentario) ? "Sem comentário" : a.Comentario)}"));

                bool querContratar = await Shell.Current.DisplayAlertAsync(
                    $"Avaliações — {petwalker.Nome}",
                    resumo,
                    "Contratar agora",
                    "Fechar");

                if (querContratar)
                    await Contratar(petwalker);
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Avaliações", $"Não foi possível carregar as avaliações: {ex.Message}", "OK");
            }
        }

        [RelayCommand]
        private async Task ExcluirPet(Pet pet)
        {
            if (pet == null) return;

            bool confirmar = await Shell.Current.DisplayAlertAsync(
                "Excluir pet",
                $"Deseja realmente excluir {pet.Nome}? O histórico de passeios e avaliações desse pet também será removido.",
                "Sim, excluir",
                "Cancelar");

            if (!confirmar) return;

            try
            {
                string token = Preferences.Get("UsuarioToken", string.Empty);
                var petService = new PetService(token);

                await petService.ExcluirPetAsync(pet.Rga, token);
                MeusPets.Remove(pet);
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Erro ao excluir pet", ex.Message, "OK");
            }
        }
    }
}