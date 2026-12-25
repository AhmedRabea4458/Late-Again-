namespace LateAgain.UI;

/// <summary>
/// Built-in 5x7 pixel-grid bitmap font table for rendering crisp uppercase text, digits,
/// and HUD punctuation directly through the existing vertex-color triangle pipeline (M6-01).
/// </summary>
internal static class PixelFont5x7
{
    public const int GlyphColumns = 5;
    public const int GlyphRows = 7;
    public const int AdvanceColumns = 6; // 5 glyph columns + 1 spacing column

    /// <summary>
    /// Returns the 7 row bitmasks (top row 0 to bottom row 6; bit 4 is leftmost column, bit 0 is rightmost)
    /// for <paramref name="character"/>. Unsupported characters fall back to space or '?'.
    /// </summary>
    public static byte[] GetGlyphRows(char character)
    {
        char upper = char.ToUpperInvariant(character);
        return upper switch
        {
            ' ' => Space,
            'A' => LetterA,
            'B' => LetterB,
            'C' => LetterC,
            'D' => LetterD,
            'E' => LetterE,
            'F' => LetterF,
            'G' => LetterG,
            'H' => LetterH,
            'I' => LetterI,
            'J' => LetterJ,
            'K' => LetterK,
            'L' => LetterL,
            'M' => LetterM,
            'N' => LetterN,
            'O' => LetterO,
            'P' => LetterP,
            'Q' => LetterQ,
            'R' => LetterR,
            'S' => LetterS,
            'T' => LetterT,
            'U' => LetterU,
            'V' => LetterV,
            'W' => LetterW,
            'X' => LetterX,
            'Y' => LetterY,
            'Z' => LetterZ,
            '0' => Digit0,
            '1' => Digit1,
            '2' => Digit2,
            '3' => Digit3,
            '4' => Digit4,
            '5' => Digit5,
            '6' => Digit6,
            '7' => Digit7,
            '8' => Digit8,
            '9' => Digit9,
            ':' => Colon,
            '/' => Slash,
            '%' => Percent,
            '!' => Exclamation,
            '-' => Hyphen,
            '.' => Period,
            ',' => Comma,
            '(' => LeftParen,
            ')' => RightParen,
            '[' => LeftBracket,
            ']' => RightBracket,
            '+' => Plus,
            '=' => EqualsSign,
            '?' => Question,
            _ => Question
        };
    }

    private static readonly byte[] Space       = { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

    private static readonly byte[] LetterA     = { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
    private static readonly byte[] LetterB     = { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
    private static readonly byte[] LetterC     = { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
    private static readonly byte[] LetterD     = { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E };
    private static readonly byte[] LetterE     = { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
    private static readonly byte[] LetterF     = { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
    private static readonly byte[] LetterG     = { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F };
    private static readonly byte[] LetterH     = { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
    private static readonly byte[] LetterI     = { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
    private static readonly byte[] LetterJ     = { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C };
    private static readonly byte[] LetterK     = { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
    private static readonly byte[] LetterL     = { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
    private static readonly byte[] LetterM     = { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
    private static readonly byte[] LetterN     = { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
    private static readonly byte[] LetterO     = { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
    private static readonly byte[] LetterP     = { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
    private static readonly byte[] LetterQ     = { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D };
    private static readonly byte[] LetterR     = { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
    private static readonly byte[] LetterS     = { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
    private static readonly byte[] LetterT     = { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
    private static readonly byte[] LetterU     = { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
    private static readonly byte[] LetterV     = { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
    private static readonly byte[] LetterW     = { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
    private static readonly byte[] LetterX     = { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 };
    private static readonly byte[] LetterY     = { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
    private static readonly byte[] LetterZ     = { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F };

    private static readonly byte[] Digit0      = { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E };
    private static readonly byte[] Digit1      = { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E };
    private static readonly byte[] Digit2      = { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F };
    private static readonly byte[] Digit3      = { 0x1F, 0x02, 0x04, 0x06, 0x01, 0x11, 0x0E };
    private static readonly byte[] Digit4      = { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 };
    private static readonly byte[] Digit5      = { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E };
    private static readonly byte[] Digit6      = { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E };
    private static readonly byte[] Digit7      = { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 };
    private static readonly byte[] Digit8      = { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E };
    private static readonly byte[] Digit9      = { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C };

    private static readonly byte[] Colon       = { 0x00, 0x04, 0x04, 0x00, 0x04, 0x04, 0x00 };
    private static readonly byte[] Slash       = { 0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10 };
    private static readonly byte[] Percent     = { 0x19, 0x19, 0x02, 0x04, 0x08, 0x13, 0x13 };
    private static readonly byte[] Exclamation = { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 };
    private static readonly byte[] Hyphen      = { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 };
    private static readonly byte[] Period      = { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C };
    private static readonly byte[] Comma       = { 0x00, 0x00, 0x00, 0x00, 0x04, 0x04, 0x08 };
    private static readonly byte[] LeftParen   = { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 };
    private static readonly byte[] RightParen  = { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 };
    private static readonly byte[] LeftBracket = { 0x0E, 0x08, 0x08, 0x08, 0x08, 0x08, 0x0E };
    private static readonly byte[] RightBracket= { 0x0E, 0x02, 0x02, 0x02, 0x02, 0x02, 0x0E };
    private static readonly byte[] Plus        = { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 };
    private static readonly byte[] EqualsSign  = { 0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00 };
    private static readonly byte[] Question    = { 0x0E, 0x11, 0x01, 0x06, 0x04, 0x00, 0x04 };
}
