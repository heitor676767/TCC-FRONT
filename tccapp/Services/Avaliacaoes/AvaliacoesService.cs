using System;
using System.Collections.Generic;
using System.Text;

namespace tccapp.Services.Avaliacaoes
{
    using global::tccapp.Models;
    using System.Collections.ObjectModel;

    namespace tccapp.Services.Avaliacoes
    {
        public class AvaliacaoService : Request
        {
            private readonly Request _request;
            private const string ApiUrlBase = "https://api-tcc-eucbhub2chhgemgy.brazilsouth-01.azurewebsites.net/Avaliacao";
            private string _token;

            public AvaliacaoService(string token)
            {
                _request = new Request();
                _token = token;
            }

            public async Task<int> PostAvaliacaoAsync(Avaliacao avaliacao)
            {
                string urlComplementar = "/Registrar";
                return await _request.PostReturnIntAsync(ApiUrlBase + urlComplementar, avaliacao, _token);
            }

            public async Task<ObservableCollection<Avaliacao>> GetAvaliacoesPorPetwalkerAsync(string cpfPetwalker)
            {
                string urlComplementar = $"/GetByPetwalker?cpfPetwalker={cpfPetwalker}";
                return await _request.GetAsync<ObservableCollection<Avaliacao>>(ApiUrlBase + urlComplementar, _token);
            }
        }
    }
}
