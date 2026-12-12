namespace M2
{
    /// <summary>
    /// Verze hry (major.minor.patch). Ke každé verzi patří vlastní soubor se změnami v changelog/vX.Y.Z.md.
    /// Ve hře je vidět v menu; v multiplayeru se porovnává při připojení (různé verze spolu hrát nemůžou).
    /// </summary>
    public static class GameVersion
    {
        public const string Number = "0.12.4";
    }
}
