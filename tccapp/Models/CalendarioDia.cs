using System;
using System.Collections.Generic;
using System.Text;

namespace tccapp.Models
{
    public class CalendarioDiaViewModel
    {
        public DateTime Data { get; set; }
        public string NumeroTexto { get; set; } = string.Empty;
        public bool EhMesAtual { get; set; }
        public Color CorFundo { get; set; } = Colors.Transparent;
        public Color CorTexto { get; set; } = Colors.Black;
        public bool Negrito { get; set; }
    }
}
