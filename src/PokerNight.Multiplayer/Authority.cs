namespace PokerNight.Multiplayer;

// Host-only data. This object is never serialized onto the peer transport.
public sealed record HostTableFrame(PublicTableState Public, IReadOnlyDictionary<Seat, Card[]> HoleCards);

public static class PrivacyProjection
{
    public static (PublicTableState Public, PrivateHand Private) ForSeat(HostTableFrame frame, Seat seat)
    {
        var table = frame.Public;
        table.ValidateEvents();
        bool dealt = table.Street is not ("idle" or "dealing");
        if (!frame.HoleCards.TryGetValue(seat, out var hand)) hand = [];
        if (hand.Length is not (0 or 2)) throw new InvalidDataException("Mão privada inválida.");
        if (!dealt)
        {
            hand = [];
            table = table with { CommunityCards = [], RevealedHands = [] };
        }
        foreach (var card in hand) card.Validate();
        foreach (var card in table.CommunityCards) card.Validate();
        if (table.RevealedHands.Count > 0)
        {
            var revealed = new Dictionary<Seat, Card[]>();
            var activePlayers = table.Players.Where(player => !player.Folded && !player.Eliminated);
            bool bettingClosed = table.Street is "showdown" or "complete" ||
                (activePlayers.Any(player => player.AllIn) && activePlayers.Count(player => !player.AllIn) <= 1);
            if (bettingClosed && table.ActiveSeat is null)
                foreach (var player in table.Players)
                    if (!player.Folded && table.RevealedHands.TryGetValue(player.Seat, out var publicCards) &&
                        frame.HoleCards.TryGetValue(player.Seat, out var actualCards) &&
                        IsSameHand(publicCards, actualCards))
                    {
                        foreach (var card in publicCards) card.Validate();
                        revealed[player.Seat] = [.. publicCards];
                    }
            table = table with { RevealedHands = revealed };
        }
        // Deep-copy private cards: do not expose a mutable host container to callers.
        return (table, new(table.SessionId, table.HandId, table.Sequence, seat, [.. hand]));
    }

    private static bool IsSameHand(Card[]? publicCards, Card[]? actualCards) =>
        publicCards is { Length: 2 } && actualCards is { Length: 2 } &&
        ((publicCards[0] == actualCards[0] && publicCards[1] == actualCards[1]) ||
         (publicCards[0] == actualCards[1] && publicCards[1] == actualCards[0]));
}

public sealed class ActionAuthority
{
    private readonly Dictionary<Guid, long> lastAccepted = new();
    private (Guid Session, long Hand, long Turn)? consumedTurn;
    private readonly object gate = new();
    public bool TryAccept(Guid connectionId, Seat boundSeat, PlayerAction action, PublicTableState table, out string reason)
    {
        lock (gate)
        {
            reason = "";
            if (action.SessionId != table.SessionId || action.HandId != table.HandId || action.TurnId != table.TurnId)
                reason = "stale_turn";
            else if (table.ActiveSeat != boundSeat) reason = "not_your_turn";
            else if (consumedTurn == (table.SessionId, table.HandId, table.TurnId)) reason = "turn_already_consumed";
            else if (action.Sequence <= 0 || lastAccepted.TryGetValue(connectionId, out var last) && action.Sequence <= last) reason = "duplicate_action";
            else if (!Enum.IsDefined(action.Action)) reason = "invalid_action";
            else
            {
                var player = table.Players.SingleOrDefault(x => x.Seat == boundSeat);
                if (player is null || player.Eliminated || player.Folded || player.AllIn) reason = "inactive_seat";
                else if (action.Amount < 0 || action.Amount > player.Chips) reason = "invalid_amount";
                else if (action.Action == PokerAction.Check && table.ToCall != 0) reason = "cannot_check";
                else if (action.Action == PokerAction.Raise && (action.Amount <= table.ToCall || action.Amount < table.MinimumRaise && action.Amount != player.Chips)) reason = "invalid_raise";
                else if (action.Action != PokerAction.Raise && action.Amount != 0) reason = "unexpected_amount";
            }
            if (reason.Length != 0) return false;
            lastAccepted[connectionId] = action.Sequence;
            consumedTurn = (table.SessionId, table.HandId, table.TurnId);
            return true;
        }
    }

    internal void ReleaseRejectedTurn(Guid sessionId, long handId, long turnId)
    {
        lock (gate)
        {
            if (consumedTurn == (sessionId, handId, turnId)) consumedTurn = null;
        }
    }

    public static PokerAction DisconnectedAction(long toCall) => toCall == 0 ? PokerAction.Check : PokerAction.Fold;
}
