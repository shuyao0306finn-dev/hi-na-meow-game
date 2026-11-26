using System;
using System.Collections.Generic;

namespace NiniUI.RankingsPullTabs
{
    // The page consumes the host's existing ledger and saved NPC snapshot.
    public interface IRankingsData
    {
        event Action Changed;
        RankedShop PlayerRow(RankBoard board);
        List<RankedShop> TopTen(RankBoard board);
        string LastDisplayed(RankBoard board);
        bool RememberDisplayed(RankBoard board, string rank);
    }
}
