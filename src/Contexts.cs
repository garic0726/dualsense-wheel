namespace DualSenseWheel;

public enum Side { Right, Left }

/// <param name="Icon">Number in <see cref="Art"/>.</param>
public sealed record Item(string Name, int Icon);

/// <summary>
/// What both wheels stand for. The left says what to do, the right what to do it to, so a pair reads as a sentence.
/// Items run clockwise from 12 o'clock and never change place; null is an empty slot.
/// </summary>
/// <param name="Unfit">Pairs (left, right) that make no sense together.</param>
public sealed record Context(string Name, int Emblem, Item?[] Right, Item?[] Left, (int Left, int Right)[]? Unfit = null)
{
    public Item?[] On(Side side) => side == Side.Right ? Right : Left;
    public bool Fits(int left, int right) => Unfit == null || !Unfit.Contains((left, right));

    /// <summary>In D-pad order: up, right, down, left. All of it is sample content.</summary>
    public static readonly Context[] All =
    [
        new("Sessions", 6,
            [new("Code review", 0), new("Frame pacing", 1), new("Radio tracker", 2), new("Audio", 3), new("Controller lab", 4), new("Field notes", 5)],
            [new("Open", 52), new("Summarise", 53), new("Continue", 54), new("Compare", 55), new("Rename", 11), new("Archive", 45)]),
        new("Actions", 13,
            [new("Answer", 56), new("Plan", 44), new("Code", 0), new("Text", 57), new("Design", 58), new("Tests", 59)],
            [new("Shorter", 60), new("Deeper", 61), new("Simpler", 62), new("Safer", 63), new("Faster", 64), new("Alternatives", 65)],
            [(3, 3), (4, 3), (4, 4)]),                                  // safer text; faster text, design
        new("Artifacts", 20,
            [new("Report", 14), new("Data table", 15), new("Chart", 16), new("Slides", 17), new("Image", 18), new("Diagram", 19)],
            [new("Explain", 66), new("Improve", 67), new("Check", 59), new("Convert", 68), new("Shorten", 60), new("Export", 35)],
            [(4, 2), (4, 4), (4, 5)]),                                  // shorten a chart, image, diagram
        new("Pages", 27,
            [new("Home", 21), new("Library", 22), new("Projects", 23), new("Settings", 24), new("Help", 46), new("History", 38)],
            [new("Open", 52), new("Search", 8), new("Pin", 10), new("Sort", 69), new("Filter", 70), new("Tidy up", 71)],
            [(3, 0), (3, 3), (3, 4), (4, 0), (4, 3), (4, 4), (5, 0), (5, 3), (5, 4)]),     // sort, filter or tidy Home, Settings, Help
    ];
}
