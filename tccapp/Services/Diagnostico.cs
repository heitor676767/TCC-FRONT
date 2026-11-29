using System.Diagnostics;

namespace tccapp.Services
{
    // Antes, vários "catch { }" engoliam o erro e a tela parecia travada sem explicação.
    // Agora o erro aparece no Output do Visual Studio e, se for falta de internet, o usuário é avisado.
    public static class Diagnostico
    {
        private static DateTime _ultimoAvisoRede = DateTime.MinValue;

        // Registra o erro no Output (Depuração). Use em lugares onde NÃO se deve incomodar o usuário.
        public static void Log(Exception ex, string contexto)
        {
            Debug.WriteLine($"[{contexto}] {ex.GetType().Name}: {ex.Message}");
        }

        // Para loops que rodam a cada poucos segundos (polling): se a causa for falta de conexão,
        // mostra UM aviso e só repete depois de 2 minutos, para não ficar travando a tela com alertas.
        public static void AvisarSemConexaoSeNecessario(Exception ex)
        {
            if (ex is not SemConexaoException)
                return;

            if (DateTime.UtcNow - _ultimoAvisoRede < TimeSpan.FromMinutes(2))
                return;

            _ultimoAvisoRede = DateTime.UtcNow;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (Shell.Current != null)
                        await Shell.Current.DisplayAlertAsync("Sem conexão", ex.Message, "OK");
                }
                catch (Exception falha)
                {
                    Log(falha, "Aviso de conexão");
                }
            });
        }
    }
}
