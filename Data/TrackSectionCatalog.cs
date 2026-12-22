using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using VISOR.Diagnostics;

namespace VISOR.TrackData
{
    /// <summary>
    /// One named stretch of a circuit, between two LapDistPct fractions. Without an end (or with
    /// an unusable one) it runs until the next section starts.
    /// </summary>
    public sealed class TrackSection
    {
        [JsonPropertyName("pct")] public float Pct { get; set; }
        [JsonPropertyName("end")] public float? End { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    }

    /// <summary>A full lap's worth of named sections for one track configuration.</summary>
    public sealed class TrackSectionSet
    {
        [JsonPropertyName("track")] public string Track { get; set; } = string.Empty;
        [JsonPropertyName("match")] public string[] Match { get; set; } = Array.Empty<string>();
        [JsonPropertyName("configs")] public string[] Configs { get; set; } = Array.Empty<string>();
        [JsonPropertyName("sections")] public List<TrackSection> Sections { get; set; } = new();

        /// <summary><see cref="IndexAt"/>'s answer between sections.</summary>
        internal const int NoSection = -1;

        /// <summary>
        /// The section at <paramref name="pct"/>: the last one starting at or before it, or
        /// <see cref="NoSection"/> once past that section's end. Ahead of the first section it is
        /// the lap's last one, carrying on across the start/finish line, unless that has an end.
        /// </summary>
        internal int IndexAt(float pct)
        {
            int i = Sections.Count - 1;
            while (i >= 0 && pct < Sections[i].Pct)
                i--;

            if (i < 0)
                return Sections[^1].End is null ? Sections.Count - 1 : NoSection;
            return pct > Sections[i].End ? NoSection : i;
        }
    }

    /// <summary>
    /// Loads Data/TrackSections.json (shipped beside the executable, user-editable) and
    /// resolves the current iRacing track to a section set.
    ///
    /// Matching is deliberately fuzzy: iRacing's machine TrackName slugs change across
    /// rescans ("spa combined" vs "spa 2023 grandprix"), so entries match on substrings of
    /// TrackName + TrackDisplayName instead of exact slugs. Config substrings guard layouts
    /// whose lap geometry differs (Silverstone National must not inherit Grand Prix
    /// percentages); an entry with no configs applies to every layout of the venue. An entry
    /// naming the exact slug beats both, so a rescan can have data of its own beside the old scan's.
    /// </summary>
    public static class TrackSectionCatalog
    {
        private static List<TrackSectionSet>? _tracks;
        private static bool _loadAttempted;
        private static readonly object _loadLock = new();

        public static TrackSectionSet? Resolve(string trackName, string trackDisplayName, string trackConfig)
            => Resolve(GetTracks(), trackName, trackDisplayName, trackConfig);

        /// <summary>Resolve against a given catalog (the loaded one, or a test's).</summary>
        internal static TrackSectionSet? Resolve(IReadOnlyList<TrackSectionSet> tracks,
            string trackName, string trackDisplayName, string trackConfig)
        {
            if (tracks.Count == 0)
                return null;

            string slug = (trackName ?? "").Trim().ToLowerInvariant();
            string haystack = slug + " " + (trackDisplayName ?? "").ToLowerInvariant();

            // Config keys match against TrackConfigName plus the TrackName slug: iRacing puts
            // the layout in the config on multi-config venues ("Road Course") but only in the
            // slug on single-config content ("imola gp" with an empty config). The display name
            // stays out of this haystack — it is venue-wide ("Sebring International Raceway"),
            // so including it would let every layout of a venue satisfy the guard.
            string configHaystack = ((trackConfig ?? "") + " " + (trackName ?? "")).ToLowerInvariant();

            string exactKey = "=" + slug;
            foreach (var track in tracks)
            {
                if (track.Configs.Length == 0 && track.Match.Contains(exactKey))
                    return track;
            }

            TrackSectionSet? configAgnostic = null;
            foreach (var track in tracks)
            {
                // A "=slug" key demands exact TrackName equality (used by imported
                // per-layout entries, where substring venue matching would let e.g.
                // "lagunaseca" swallow "lagunaseca school"). Plain keys are venue
                // substrings matched against slug + display name.
                if (!track.Match.Any(m => m.StartsWith('=')
                        ? slug == m[1..]
                        : haystack.Contains(m)))
                    continue;

                if (track.Configs.Length == 0)
                    configAgnostic ??= track;
                else if (track.Configs.Any(c => ContainsToken(configHaystack, c)))
                    return track;
            }
            return configAgnostic;
        }

        /// <summary>
        /// Whole-word containment for config keys. Venue matching stays substring-based
        /// (so "rburgring" covers Nürburgring/Nuerburgring/nurburgring), but config keys
        /// must land on word boundaries: "gp" matches "nurburgring gp" yet not
        /// "nurburgring gpshort" — the without-Arena layout must stay unresolved rather
        /// than inherit full Grand Prix percentages. Digits count as word characters, so
        /// "24" matches "24 heures" but not the year in "spa 2024 up".
        /// </summary>
        private static bool ContainsToken(string haystack, string key)
        {
            int start = 0;
            while (true)
            {
                int i = haystack.IndexOf(key, start, StringComparison.Ordinal);
                if (i < 0) return false;
                int end = i + key.Length;
                bool leftOk = i == 0 || !char.IsLetterOrDigit(haystack[i - 1]);
                bool rightOk = end == haystack.Length || !char.IsLetterOrDigit(haystack[end]);
                if (leftOk && rightOk) return true;
                start = i + 1;
            }
        }

        private static List<TrackSectionSet> GetTracks()
        {
            lock (_loadLock)
            {
                if (!_loadAttempted)
                {
                    _loadAttempted = true;
                    _tracks = Load();
                }
                return _tracks ?? new List<TrackSectionSet>();
            }
        }

        private static List<TrackSectionSet>? Load()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Data", "TrackSections.json");
            try
            {
                if (!File.Exists(path))
                {
                    Log.Warning($"[TrackSections] Catalog not found at {path}");
                    return null;
                }

                var tracks = Parse(File.ReadAllText(path));
                if (tracks != null)
                    Log.Info($"[TrackSections] Loaded {tracks.Count} track entries from catalog");
                return tracks;
            }
            catch (Exception ex)
            {
                Log.Warning($"[TrackSections] Failed to load catalog: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Parses catalog JSON into normalized entries. Returns null when there is no 'tracks'
        /// array; a document that isn't JSON at all throws JsonException.
        /// </summary>
        internal static List<TrackSectionSet>? Parse(string json)
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("tracks", out var tracksElement) ||
                tracksElement.ValueKind != JsonValueKind.Array)
            {
                Log.Warning("[TrackSections] Catalog has no 'tracks' array");
                return null;
            }

            // The catalog is hand-edited, so entries are read one at a time: a malformed entry
            // is skipped with a warning instead of taking every other track down with it.
            var tracks = new List<TrackSectionSet>();
            int index = 0;
            foreach (var element in tracksElement.EnumerateArray())
            {
                try
                {
                    var track = element.Deserialize<TrackSectionSet>();
                    if (track != null && Normalize(track))
                        tracks.Add(track);
                    else
                        Log.Warning($"[TrackSections] Skipping entry {index} ('{track?.Track}'): no usable match keys or sections");
                }
                catch (JsonException ex)
                {
                    Log.Warning($"[TrackSections] Skipping malformed entry {index}: {ex.Message}");
                }
                index++;
            }
            return tracks;
        }

        /// <summary>
        /// Normalizes one entry in place (lowercase keys, sections in lap order) and drops the
        /// parts Resolve can't use safely: a blank match key would match every track, a blank
        /// config key makes the whole-word search run off the end of the string, and a section
        /// without a name or with a pct outside the lap has nothing to show. An end that isn't
        /// between the section's start and the end of the lap is ignored. Returns false when
        /// no match key or no section is left.
        /// </summary>
        private static bool Normalize(TrackSectionSet track)
        {
            track.Match = (track.Match ?? Array.Empty<string>())
                .Where(m => !string.IsNullOrWhiteSpace(m) && m.Trim() != "=")
                .Select(m => m.ToLowerInvariant())
                .ToArray();
            track.Configs = (track.Configs ?? Array.Empty<string>())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.ToLowerInvariant())
                .ToArray();
            track.Sections = (track.Sections ?? new List<TrackSection>())
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Name) && s.Pct >= 0f && s.Pct <= 1f)
                .ToList();
            track.Sections.Sort((a, b) => a.Pct.CompareTo(b.Pct));
            foreach (var section in track.Sections)
            {
                if (!(section.End > section.Pct && section.End <= 1f))
                    section.End = null;
            }

            return track.Match.Length > 0 && track.Sections.Count > 0;
        }
    }
}
