using tccapp.Models;

namespace tccapp.Services.Passeios
{
    public class PasseioService : Request
    {
        private readonly Request _request;
        private const string apiUrlBase = ApiConfig.BaseUrl + "/Passeio";
        private readonly string _token;

        public PasseioService(string token)
        {
            _request = new Request();
            _token = token;
        }

        // Pede um passeio pra um petwalker específico. Duracao em minutos.
        // Corrigido: a API responde com PasseioDto (igual GetMeusAsync), não a entidade
        // Passeio completa — o tipo antigo deixava tudo vindo vazio silenciosamente.
        public async Task<PasseioDto> SolicitarAsync(
            string rga, string cpfPetwalker, int duracao,
            decimal latitude, decimal longitude, string cep, string numero)
        {
            var dto = new
            {
                Rga = rga,
                CpfPetwalker = cpfPetwalker,
                DataPass = DateTime.Now,
                Duracao = duracao,
                Latitude = latitude,
                Longitude = longitude,
                Cep = cep,
                Numero = numero
            };

            return await _request.PostAsync<object, PasseioDto>(apiUrlBase + "/Solicitar", dto, _token);
        }

        // Corrigido: a API devolve PasseioDto (campos achatados), não a entidade Passeio
        // inteira — usar o tipo errado aqui fazia PetNome/PetwalkerNome virem sempre vazios.
        public async Task<List<PasseioDto>> GetMeusAsync()
        {
            return await _request.GetAsync<List<PasseioDto>>(apiUrlBase + "/Meus", _token);
        }

        // Preço por minuto e mínimos de distância/tempo, vindos da API (fonte única das regras).
        public async Task<RegrasCobrancaDto> GetRegrasAsync()
        {
            return await _request.GetAsync<RegrasCobrancaDto>(apiUrlBase + "/Regras", _token);
        }

        public async Task<PasseioDto> GetPorIdAsync(int idPasseio)
        {
            return await _request.GetAsync<PasseioDto>($"{apiUrlBase}/{idPasseio}", _token);
        }

        public async Task<string> AceitarAsync(int idPasseio)
        {
            return await _request.PutAsync<object, string>($"{apiUrlBase}/{idPasseio}/Aceitar", new { }, _token);
        }

        public async Task<string> RecusarAsync(int idPasseio)
        {
            return await _request.PutAsync<object, string>($"{apiUrlBase}/{idPasseio}/Recusar", new { }, _token);
        }

        public async Task<string> IniciarAsync(int idPasseio)
        {
            return await _request.PutAsync<object, string>($"{apiUrlBase}/{idPasseio}/Iniciar", new { }, _token);
        }

        public async Task<string> FinalizarAsync(int idPasseio, decimal valor, double distanciaKm = 0, string metodoPagamento = "Cartao")
        {
            string valorStr = valor.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string distStr = distanciaKm.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string metodoEncoded = Uri.EscapeDataString(metodoPagamento);

            return await _request.PutAsync<object, string>(
                $"{apiUrlBase}/{idPasseio}/Finalizar?valor={valorStr}&distanciaKm={distStr}&metodoPagamento={metodoEncoded}",
                new { },
                _token);
        }
        public async Task<string> CancelarAsync(int idPasseio)
        {
            return await _request.PutAsync<object, string>($"{apiUrlBase}/{idPasseio}/Cancelar", new { }, _token);
        }
    }
}