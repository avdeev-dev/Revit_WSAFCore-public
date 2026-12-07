using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WFAS.Update
{
    // Pure precondition for future publisher adapters, not a provenance verifier.
    // All evidence must first be independently read and verified from GitHub.
    public static class PublicationSourcePolicy
    {
        public static bool Allows(string sourceRef, string currentMainSha, string buildSha,
            string approvedSha, IEnumerable<int> verifiedBuildYears, bool explicitApproval,
            bool liveAccepted, Channel releaseChannel)
        {
            if (sourceRef != "refs/heads/main" || !ValidSha(currentMainSha) ||
                !string.Equals(currentMainSha, buildSha, StringComparison.Ordinal) ||
                !string.Equals(buildSha, approvedSha, StringComparison.Ordinal) ||
                !explicitApproval || !Enum.IsDefined(typeof(Channel), releaseChannel) ||
                verifiedBuildYears == null) return false;
            // Exactly one successful verified build per supported year.
            if (!verifiedBuildYears.OrderBy(y => y).SequenceEqual(new[] { 2024, 2025, 2026, 2027 }))
                return false;
            // A candidate prerelease may be supplied for live acceptance only
            // by explicit approval. A normal employee release requires live acceptance.
            return releaseChannel == Channel.Alpha || liveAccepted;
        }

        // New single-stream releases require acceptance. Unpublished CI artifacts
        // remain available for testing without an employee-facing release.
        public static bool AllowsUnified(string sourceRef, string currentMainSha, string buildSha,
            string approvedSha, IEnumerable<int> verifiedBuildYears, bool explicitApproval, bool liveAccepted)
            => Allows(sourceRef, currentMainSha, buildSha, approvedSha, verifiedBuildYears,
                explicitApproval, liveAccepted, Channel.Stable);

        static bool ValidSha(string value) =>
            value != null && Regex.IsMatch(value, @"\A[0-9a-f]{40}\z");
    }
}
