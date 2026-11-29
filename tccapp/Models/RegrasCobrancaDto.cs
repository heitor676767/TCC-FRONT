namespace tccapp.Models
{
    // Espelha GET /Passeio/Regras. Os valores padrão valem se a API não responder.
    public class RegrasCobrancaDto
    {
        public decimal PrecoPorMinuto { get; set; } = 0.80m;
        public double DistanciaMinimaKm { get; set; } = 0.5;
        public double FracaoTempoMinimo { get; set; } = 1.0 / 3.0;
    }
}
