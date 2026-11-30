using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Net;
using System.Net.Http.Headers;

namespace tccapp.Services
{
    // Falha de rede ou tempo esgotado (nenhuma resposta do servidor).
    // A mensagem já é amigável: pode ser mostrada direto ao usuário.
    public class SemConexaoException : Exception
    {
        public SemConexaoException(string mensagem, Exception? inner = null) : base(mensagem, inner) { }
    }

    public class Request
    {
        // Um único HttpClient para o app inteiro. Criar um novo a cada requisição esgota sockets
        // e deixa o app lento. O tempo limite é controlado em cada requisição (EnviarAsync).
        private static readonly HttpClient _http = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

        // Folga para o Azure "acordar" (o App Service e o banco podem estar dormindo).
        private static readonly TimeSpan _tempoLimite = TimeSpan.FromSeconds(45);

        private static bool _deslogando = false;

        // Acorda a API e o banco enquanto o usuário ainda está digitando o login.
        // Chamado uma vez na abertura do app (App.CreateWindow). Nunca lança erro.
        public static async Task AquecerServidorAsync()
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                using HttpResponseMessage resposta = await _http.GetAsync(
                    $"{ApiConfig.BaseUrl}/Usuarios/VerificarEmail?email=aquecimento%40petwalker.app", cts.Token);
            }
            catch (Exception ex)
            {
                Diagnostico.Log(ex, "Aquecimento do servidor");
            }
        }

        private static bool EhFalhaTemporaria(HttpStatusCode status) =>
            status == HttpStatusCode.BadGateway
            || status == HttpStatusCode.ServiceUnavailable
            || status == HttpStatusCode.GatewayTimeout;

        // Envia a requisição. Só GET é repetido automaticamente (é seguro repetir);
        // POST/PUT/DELETE não, para não duplicar uma ação que o servidor já tenha processado.
        private static async Task<(HttpStatusCode Status, string Corpo)> EnviarAsync(
            HttpMethod metodo, string uri, string token, object? corpo = null, bool podeRepetir = false)
        {
            int maxTentativas = podeRepetir ? 2 : 1;
            bool enviaCorpo = metodo == HttpMethod.Post || metodo == HttpMethod.Put;

            for (int tentativa = 1; ; tentativa++)
            {
                try
                {
                    using var cts = new CancellationTokenSource(_tempoLimite);
                    using var requisicao = new HttpRequestMessage(metodo, uri);
                    requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                    if (enviaCorpo)
                    {
                        requisicao.Content = new StringContent(JsonConvert.SerializeObject(corpo));
                        requisicao.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    }

                    using HttpResponseMessage resposta = await _http.SendAsync(requisicao, cts.Token);
                    string texto = await resposta.Content.ReadAsStringAsync(cts.Token);

                    // 502/503/504 = servidor ainda acordando no Azure: vale tentar de novo.
                    if (tentativa < maxTentativas && EhFalhaTemporaria(resposta.StatusCode))
                    {
                        await Task.Delay(2000);
                        continue;
                    }

                    return (resposta.StatusCode, texto);
                }
                catch (TaskCanceledException ex) when (tentativa >= maxTentativas)
                {
                    throw new SemConexaoException(
                        "O servidor demorou para responder. Verifique sua internet e tente novamente.", ex);
                }
                catch (HttpRequestException ex) when (tentativa >= maxTentativas)
                {
                    throw new SemConexaoException(
                        "Sem conexão com o servidor. Verifique sua internet e tente novamente.", ex);
                }
                catch (TaskCanceledException)
                {
                    await Task.Delay(1500);
                }
                catch (HttpRequestException)
                {
                    await Task.Delay(1500);
                }
            }
        }

        // Transforma a resposta de erro da API em um texto legível para o usuário.
        private static string MensagemAmigavel(HttpStatusCode status, string corpo)
        {
            int codigo = (int)status;

            if (codigo >= 500)
                return "O servidor está indisponível no momento. Tente novamente em instantes.";

            if (status == HttpStatusCode.Forbidden)
                return "Você não tem permissão para fazer isso.";

            string texto = (corpo ?? string.Empty).Trim();

            // Erros de validação do ASP.NET chegam como JSON (ProblemDetails)
            if (texto.StartsWith("{"))
            {
                try
                {
                    JObject json = JObject.Parse(texto);

                    JObject? erros = json["errors"] as JObject;
                    string? primeiroErro = erros?.Properties().FirstOrDefault()?.Value?.FirstOrDefault()?.ToString();
                    if (!string.IsNullOrWhiteSpace(primeiroErro))
                        return primeiroErro;

                    string? titulo = json["title"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(titulo))
                        return titulo;
                }
                catch (Exception ex)
                {
                    Diagnostico.Log(ex, "Request.MensagemAmigavel");
                }
            }

            // Página HTML de erro (proxy do Azure, por exemplo): não mostrar o HTML ao usuário
            if (texto.StartsWith("<"))
                return "O servidor está indisponível no momento. Tente novamente em instantes.";

            // A API monta algumas mensagens como "mensagem _ InnerException": fica só a mensagem.
            int separador = texto.IndexOf(" _ ", StringComparison.Ordinal);
            if (separador >= 0)
                texto = texto.Substring(0, separador);

            texto = texto.TrimEnd('_', '-', ' ');

            if (!string.IsNullOrWhiteSpace(texto))
                return texto;

            return status == HttpStatusCode.NotFound
                ? "Não encontrado."
                : $"Não foi possível concluir a operação (código {codigo}).";
        }

        private static void VerificarResposta(HttpStatusCode status, string corpo)
        {
            if (status == HttpStatusCode.Unauthorized)
            {
                string tokenSalvo = Preferences.Get("UsuarioToken", string.Empty);

                if (!string.IsNullOrEmpty(tokenSalvo) && !_deslogando)
                {
                    _deslogando = true;

                    Preferences.Remove("UsuarioToken");
                    Preferences.Remove("UsuarioCpf");
                    Preferences.Remove("UsuarioTipo");

                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        try
                        {
                            if (Shell.Current != null)
                            {
                                await Shell.Current.DisplayAlertAsync(
                                    "Sessão encerrada",
                                    "Este aparelho foi desconectado da sua conta.",
                                    "OK");

                                await Shell.Current.GoToAsync("//Inicio");
                            }
                        }
                        finally
                        {
                            _deslogando = false;
                        }
                    });
                }

                throw new UnauthorizedAccessException("Sessão encerrada.");
            }

            int codigo = (int)status;
            if (codigo < 200 || codigo > 299)
                throw new Exception(MensagemAmigavel(status, corpo));
        }

        public async Task<int> PostReturnIntAsync<TResult>(string uri, TResult data, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Post, uri, token, data);
            VerificarResposta(status, corpo);

            return int.Parse(corpo);
        }

        public async Task<TResult> PostAsync<TResult>(string uri, TResult data, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Post, uri, token, data);
            VerificarResposta(status, corpo);

            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(corpo)!);
        }

        public async Task<TResult> PostAsync<TData, TResult>(string uri, TData data, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Post, uri, token, data);
            VerificarResposta(status, corpo);

            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(corpo)!);
        }

        public async Task<TResult> GetAsync<TResult>(string uri, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Get, uri, token, podeRepetir: true);
            VerificarResposta(status, corpo);

            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(corpo)!);
        }

        public async Task<int> PutAsync<TResult>(string uri, TResult data, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Put, uri, token, data);
            VerificarResposta(status, corpo);

            return int.Parse(corpo);
        }

        public async Task<TResult> PutAsync<TData, TResult>(string uri, TData data, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Put, uri, token, data);
            VerificarResposta(status, corpo);

            if (typeof(TResult) == typeof(string))
                return (TResult)(object)corpo;

            if (string.IsNullOrWhiteSpace(corpo))
                return default!;

            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(corpo)!);
        }

        public async Task<int> DeleteAsync(string uri, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Delete, uri, token);
            VerificarResposta(status, corpo);

            return int.Parse(corpo);
        }

        public async Task DeleteNoContentAsync(string uri, string token)
        {
            var (status, corpo) = await EnviarAsync(HttpMethod.Delete, uri, token);
            VerificarResposta(status, corpo);
        }
    }
}
