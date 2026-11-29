using Newtonsoft.Json;
using System;
using System.Net;
using System.Net.Http.Headers;

namespace tccapp.Services
{
    public class Request
    {
        private static bool _deslogando = false;

        private static void VerificarAutorizacao(HttpResponseMessage response, string serialized)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (!_deslogando)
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

            if (!response.IsSuccessStatusCode)
                throw new Exception(serialized);
        }

        public async Task<int> PostReturnIntAsync<TResult>(string uri, TResult data, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var content = new StringContent(JsonConvert.SerializeObject(data));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            HttpResponseMessage response = await httpClient.PostAsync(uri, content);

            string serialized = await response.Content.ReadAsStringAsync();
            VerificarAutorizacao(response, serialized);

            return int.Parse(serialized);
        }

        public async Task<TResult> PostAsync<TResult>(string uri, TResult data, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var content = new StringContent(JsonConvert.SerializeObject(data));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            HttpResponseMessage response = await httpClient.PostAsync(uri, content);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);
            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(serialized)!);
        }

        public async Task<TResult> PostAsync<TData, TResult>(string uri, TData data, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var content = new StringContent(JsonConvert.SerializeObject(data));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            HttpResponseMessage response = await httpClient.PostAsync(uri, content);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);
            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(serialized)!);
        }

        public async Task<TResult> GetAsync<TResult>(string uri, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            HttpResponseMessage response = await httpClient.GetAsync(uri);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);
            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(serialized)!);
        }

        public async Task<int> PutAsync<TResult>(string uri, TResult data, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var content = new StringContent(JsonConvert.SerializeObject(data));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            HttpResponseMessage response = await httpClient.PutAsync(uri, content);

            string serialized = await response.Content.ReadAsStringAsync();
            VerificarAutorizacao(response, serialized);

            return int.Parse(serialized);
        }

        public async Task<TResult> PutAsync<TData, TResult>(string uri, TData data, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var content = new StringContent(JsonConvert.SerializeObject(data));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            HttpResponseMessage response = await httpClient.PutAsync(uri, content);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);

            if (typeof(TResult) == typeof(string))
                return (TResult)(object)serialized;

            if (string.IsNullOrWhiteSpace(serialized))
                return default!;

            return await Task.Run(() => JsonConvert.DeserializeObject<TResult>(serialized)!);
        }

        public async Task<int> DeleteAsync(string uri, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            HttpResponseMessage response = await httpClient.DeleteAsync(uri);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);
            return int.Parse(serialized);
        }

        public async Task DeleteNoContentAsync(string uri, string token)
        {
            using HttpClient httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            HttpResponseMessage response = await httpClient.DeleteAsync(uri);
            string serialized = await response.Content.ReadAsStringAsync();

            VerificarAutorizacao(response, serialized);
        }
    }
}