namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Tek seferlik basışları bir sonraki okumaya kadar tut. Tick'ler arasında (33 ms) biten kısa basışlar kaybolmaz.
    /// </summary>
    public class ButtonPressLatch
    {
        bool pressed;

        /// <summary>Bir basış kaydet. Birden fazla basış tek sayılır.</summary>
        public void RegisterPress() => pressed = true;

        /// <summary>Bekleyen basışı at.</summary>
        public void Clear() => pressed = false;

        /// <summary>Son çağrıdan beri en az bir basış olduysa true döndür ve sıfırla.</summary>
        public bool Consume()
        {
            bool result = pressed;
            pressed = false;
            return result;
        }
    }
}
