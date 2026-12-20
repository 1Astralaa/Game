namespace DeepContract.Game.Company
{
    /// <summary>
    /// How long the current expedition has been going. There's no clock to beat: you dive
    /// for as long as you like, and the ocean changes at midnight (UTC). The first minutes
    /// are quiet (see <see cref="Creatures.CreatureDirector.GraceSeconds"/>).
    /// </summary>
    public sealed class Shift
    {
        public float Elapsed { get; private set; }

        public void Reset() => Elapsed = 0f;

        public void Update(float dt) => Elapsed += dt;
    }
}
