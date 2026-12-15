using System.Numerics;

namespace FootballGame.Core.Ai;

/// <summary>The order Python loops over a set of tiles in.
///
/// ai.tackle_attempts loops over a set, and when two tackles are equally likely it keeps the
/// first. Which comes first depends on how Python stores sets: arbitrary, but the same every
/// time, and it changes what the AI thinks of some positions. So the exact copy needs it.
/// Nothing about football is in here: if the AI no longer has to match Python, delete this and
/// loop over the tiles in neighbour order.
///
/// A set is a table of slots. A tile goes in the slot its hash points at, or in another one
/// worked out from the hash if that's full, and looping goes through the slots in order. This
/// follows CPython's setobject.c and tupleobject.c (the same from Python 3.8 to 3.13).</summary>
internal static class PythonSetOrder
{
    /// <summary>The order of `tiles - removed`, where tiles is a set that was filled in the order
    /// given. For up to 6 tiles (the neighbours of one tile).</summary>
    public static List<Hex> Difference(List<Hex> tiles, List<Hex> removed)
    {
        // A fifth tile makes Python move the set to a table of 32
        var set = tiles.Count < 5 ? Fill(8, tiles) : Fill(32, [.. Fill(8, tiles.GetRange(0, 5)), .. tiles.Skip(5)]);

        // With little to remove, Python copies the whole set and then removes. A copy of 5 or 6
        // goes in a table of 16; a smaller one is an exact copy.
        if (tiles.Count / 4 > removed.Count)
            return tiles.Count < 5 ? set : Fill(16, set);

        // Otherwise it adds what's left to a new set, one at a time
        var left = set.Where(tile => !removed.Contains(tile)).ToList();
        return left.Count < 5 ? Fill(8, left) : Fill(32, [.. Fill(8, left.GetRange(0, 5)), .. left.Skip(5)]);
    }

    /// <summary>Put tiles in an empty table, and read them back in slot order.</summary>
    private static List<Hex> Fill(int size, List<Hex> tiles)
    {
        var slots = new Hex?[size];
        foreach (var tile in tiles)
            slots[FreeSlot(slots, Hash(tile))] = tile;

        var order = new List<Hex>(tiles.Count);
        foreach (var slot in slots)
            if (slot is { } tile)
                order.Add(tile);
        return order;
    }

    private static int FreeSlot(Hex?[] slots, ulong hash)
    {
        ulong mask = (ulong)slots.Length - 1;
        ulong slot = hash & mask;
        for (ulong rest = hash; ;)
        {
            // Try the 9 slots after it too, if the table has that many
            ulong last = slot + 9 <= mask ? slot + 9 : slot;
            for (ulong i = slot; i <= last; i++)
                if (slots[i] == null)
                    return (int)i;
            rest >>= 5;
            slot = (slot * 5 + 1 + rest) & mask;
        }
    }

    /// <summary>Python's hash((q, r)).</summary>
    private static ulong Hash(Hex tile)
    {
        const ulong prime1 = 11400714785074694791, prime2 = 14029467366897019727, prime5 = 2870177450012600261;
        ulong hash = prime5;
        unchecked
        {
            foreach (int number in (ReadOnlySpan<int>)[tile.Q, tile.R])
            {
                long own = number == -1 ? -2 : number;      // -1 means "error" inside Python
                hash += (ulong)own * prime2;
                hash = BitOperations.RotateLeft(hash, 31) * prime1;
            }
            hash += 2 ^ (prime5 ^ 3527539);
        }
        return hash == ulong.MaxValue ? 1546275796 : hash;
    }
}
