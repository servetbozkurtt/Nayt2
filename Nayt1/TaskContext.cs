namespace Nayt1;

/// <summary>
/// Göreç çalışma context'i. Oyun referansı, iptal token'ı ve ilgili durumu
/// görev modülleri arasında paylaşmak için kullanılır. Form1'den bağımsız olarak
/// test edilebilir veya farklı UI'lerden başlatılabilir.
/// </summary>
public class TaskContext
{
    /// <summary>Oyun penceresi ile ilgili bilgi ve girdi gönderme yöntemleri.</summary>
    public Game Game { get; }

    /// <summary>Gövenli şekilde iptal edilebilir görev yürütmesi için token.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Görev çalıştırılırken geçici olarak kullanılan log yazma yöneticisi.</summary>
    public Action<string> Log { get; set; }

    /// <summary>Yeni bir TaskContext örneği oluşturur.</summary>
    /// <param name="game">Oyun penceresi ile etkileşim için Game örneği.</param>
    /// <param name="cancellationToken">İşlem iptalını denetlemek için token.</param>
    public TaskContext(Game game, CancellationToken cancellationToken)
    {
        Game = game ?? throw new ArgumentNullException(nameof(game));
        CancellationToken = cancellationToken;
        Log = s => { /* varsayılan: sessiz */ };
    }
}