namespace PeerMarking.Services
{
    // Singleton in-memory blacklist for invalidated JWT tokens
    // Tokens are removed automatically once they expire
    public class TokenBlacklistService
    {
        // token jti → expiry time
        private readonly Dictionary<string, DateTime> _blacklist = new();
        private readonly Lock _lock = new();

        public void Blacklist(string jti, DateTime expiry)
        {
            lock (_lock)
            {
                _blacklist[jti] = expiry;
                PurgeExpired();
            }
        }

        public bool IsBlacklisted(string jti)
        {
            lock (_lock)
            {
                return _blacklist.ContainsKey(jti)
                    && _blacklist[jti] > DateTime.UtcNow;
            }
        }

        private void PurgeExpired()
        {
            var expired = _blacklist
                .Where(x => x.Value <= DateTime.UtcNow)
                .Select(x => x.Key)
                .ToList();

            foreach (var key in expired)
                _blacklist.Remove(key);
        }
    }
}
