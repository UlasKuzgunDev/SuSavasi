namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Ateş kapısı: ateş kapalıyken (imleç kilidi açık) başlayan bir tık, tuş bırakılana kadar ateş sayılmaz.
    /// Böylece imleci yeniden kilitleyen tık ateş etmez.
    /// </summary>
    public class FireGate
    {
        bool suppressed;

        /// <summary>Ateş kapalı olduğunu bildir; tuş bırakılana kadar bastırmayı başlatır.</summary>
        public void Suppress() => suppressed = true;

        /// <summary>Bastırmayı kaldır.</summary>
        public void Reset() => suppressed = false;

        /// <summary>
        /// Bu örneklemde ateş edilsin mi. Kapalıysa false ve bastırma başlar. Bastırma sürerken tuş basılıysa false;
        /// tuş bırakılınca bastırma biter (o örnekleme dahil false). Aksi halde held veya pressedSinceLast.
        /// </summary>
        public bool Allow(bool enabled, bool held, bool pressedSinceLast)
        {
            if (!enabled)
            {
                suppressed = true;
                return false;
            }

            if (suppressed)
            {
                if (!held)
                    suppressed = false;
                return false;
            }

            return held || pressedSinceLast;
        }
    }
}
