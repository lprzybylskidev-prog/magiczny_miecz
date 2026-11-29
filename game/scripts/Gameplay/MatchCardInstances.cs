#nullable enable

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchCardInstances
{
    public long Last { get; private set; }

    public long Next() => ++Last;

    public void Restore(long last) => Last = last;

    public DrawnCard Draw(MatchDeck? deck, CardSetup card) => new(Next(), deck, card);
}
