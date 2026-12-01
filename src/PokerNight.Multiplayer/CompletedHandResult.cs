namespace PokerNight.Multiplayer;

public sealed record CompletedHandSeat(Seat Seat, long Chips, bool Eliminated, int RecordedActions);

// Only these fields are retained after the session for comparison between participants.
public sealed record CompletedHandResult(long HandId, long TurnId, int CommunityCardCount, long Pot,
    CompletedHandSeat[] Seats, TablePotAward[] Awards, Seat? TournamentWinner)
{
    internal static CompletedHandResult? FromTable(PublicTableState table)
    {
        if (table.Street != "complete" || table.ActiveSeat is not null || table.Players is not { Length: 5 } ||
            table.Players.Any(player => player is null) || table.CommunityCards is null)
            return null;

        var actions = (table.RecentActions ?? []).ToLookup(action => action.Seat);
        var seats = table.Players.OrderBy(player => player.Seat)
            .Select(player => new CompletedHandSeat(player.Seat, player.Chips, player.Eliminated, actions[player.Seat].Count()))
            .ToArray();
        var result = new CompletedHandResult(table.HandId, table.TurnId, table.CommunityCards.Length, table.Pot,
            seats, table.PotAwards ?? [], table.TournamentWinner);
        return result.IsValid() ? result : null;
    }

    internal bool IsValid() =>
        HandId > 0 && TurnId >= 0 && CommunityCardCount is 0 or 3 or 4 or 5 && Pot == 0 &&
        Seats is { Length: 5 } && Seats.All(seat => seat is { Chips: >= 0, RecordedActions: >= 0 and <= 64 }) &&
        Seats.Select(seat => seat.Seat).Distinct().Count() == 5 &&
        Awards is { Length: <= 5 } && Awards.All(award => award is { Amount: > 0, Winners.Length: >= 1 and <= 5 } &&
            award.Winners.Distinct().Count() == award.Winners.Length);
}
