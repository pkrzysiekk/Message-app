using System.Collections.Concurrent;

namespace Message_Backend.Presentation.Realtime;

/// <summary>
/// Counts open hub connections per user (several tabs = several connections), so a user is
/// online from their first connection until their last one closes. Kept in memory: with more
/// than one API instance this would move to a shared store such as Redis.
/// </summary>
public class PresenceTracker
{
    private readonly ConcurrentDictionary<int, int> _connections = new();

    /// <returns>True when this is the user's first connection (they just came online).</returns>
    public bool Connected(int userId) => _connections.AddOrUpdate(userId, 1, (_, n) => n + 1) == 1;

    /// <returns>True when this was the user's last connection (they just went offline).</returns>
    public bool Disconnected(int userId)
    {
        while (true)
        {
            if (!_connections.TryGetValue(userId, out var count)) return false;
            if (count <= 1)
            {
                if (_connections.TryRemove(new KeyValuePair<int, int>(userId, count))) return true;
            }
            else if (_connections.TryUpdate(userId, count - 1, count)) return false;
        }
    }
}
