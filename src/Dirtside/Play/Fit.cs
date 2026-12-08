using System.Globalization;
using Dirtside.Gfx;

namespace Dirtside.Play;

/// <summary>Which graphics a PC gets before its player has chosen any, and what is said when it has too little.</summary>
public static class Fit
{
    // What the card must have free, megabytes: measured with Windows' own count of this game (docs/reports/play-release.md), at 1920x1080, with a margin for a long battle.
    public const int Normal = 5200, Low = 2600;
    /// <summary>Windows' own memory, megabytes: the game takes about 4300 in a battle.</summary>
    public const int Windows = 7000;

    public readonly record struct Choice(string Quality, float Scale, string Why);

    /// <param name="free">Megabytes of the card this game may take now.</param>
    /// <param name="shared">The card is part of the processor.</param>
    /// <param name="high">Lines of the screen.</param>
    public static Choice Choose(int free, bool shared, int high)
    {
        // Every pixel costs: a large screen is drawn smaller and stretched, panels stay sharp.
        float Share(float lines) => Math.Clamp(MathF.Round(lines / Math.Max(high, 1), 2), 0.5f, 1);
        if (shared) return new("low", Share(720), "the card is part of the processor");
        // track/render-perf: TAA rebuilds the picture full size from a smaller one, so normal starts at 0.77 of the screen (at most), which looks
        // nearly as sharp and costs about 40% less per pixel.
        return free >= Normal + (high > 1200 ? 800 : 0) ? new("normal", MathF.Min(0.77f, Share(1440)), $"{free} MB are free") : new("low", Share(900), $"only {free} MB are free");
    }

    /// <summary>Null when there is enough. Otherwise a question for the player: start anyway?</summary>
    public static string? TooLittle(string card, long cardHas, int cardFree, bool shared, long windows)
    {
        string G(long mb) => (mb / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " GB"; const string ask = "\n\nIt may be very slow or stop. Start it anyway?";
        if (windows < Windows) return $"This PC has {G(windows)} of memory. The game needs 8 GB." + ask;
        if (shared) return cardHas < Low ? $"The graphics of this PC ({card}) can use {G(cardHas)} of memory. The game needs about {G(Low)} on low." + ask : null;
        if (cardHas < Low) return $"The graphics card ({card}) has {G(cardHas)} of memory. The game needs about {G(Low)} on low." + ask;
        return cardFree < Low ? $"Only {G(cardFree)} of the graphics card's {G(cardHas)} of memory are free. The game needs about {G(Low)} on low.\n\nClose other games and videos first." + ask : null;
    }
}
