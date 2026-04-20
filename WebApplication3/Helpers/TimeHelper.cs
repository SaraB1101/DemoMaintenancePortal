namespace UserPortal.Helpers
{
    /// <summary>
    /// Utility methods for converting absolute timestamps into human-readable relative text.
    /// </summary>
    public static class TimeHelper
    {
        /// <summary>
        /// Returns a relative time label such as "minutes ago" from a UTC timestamp.
        /// </summary>
        public static string TimeAgo(DateTime dateTime)
        {
            var span = DateTime.UtcNow - dateTime;

            if (span.TotalMinutes < 1)
                return "just now";

            if (span.TotalMinutes < 60)
                return $"{(int)span.TotalMinutes} minutes ago";

            if (span.TotalHours < 24)
                return $"{(int)span.TotalHours} hours ago";

            if (span.TotalDays < 7)
                return $"{(int)span.TotalDays} days ago";

            if (span.TotalDays < 30)
                return $"{(int)(span.TotalDays / 7)} weeks ago";

            if (span.TotalDays < 365)
                return $"{(int)(span.TotalDays / 30)} months ago";

            return $"{(int)(span.TotalDays / 365)} years ago";
        }
    }
}