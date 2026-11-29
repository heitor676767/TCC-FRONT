using System;
using System.Collections.Generic;
using System.Text;

namespace tccapp.Models
{
    public class HistoricoItemViewModel
    {
        public int IdPasseio { get; set; }
        public string NomeExibicao { get; set; } = string.Empty;
        public string Descricao { get; set; } = string.Empty;
        public string Modalidade { get; set; } = string.Empty;
        public string ValorTexto { get; set; } = "0";
        public DateTime DataPasseio { get; set; }
    }
}
