namespace Parsh.Core;

public sealed class ParsedDocument
{
    public required string Title { get; init; }
    public required IReadOnlyList<DocumentPage> Pages { get; init; }
    public required DocumentMetadata Metadata { get; init; }
}

public sealed class DocumentMetadata
{
    public string? Author { get; init; }
    public string? Creator { get; init; }
    public string? Producer { get; init; }
    public DateTime? CreationDate { get; init; }
    public DateTime? ModificationDate { get; init; }
    public string? Subject { get; init; }
    public string? Keywords { get; init; }
}

public abstract class DocumentPage
{
    public required string PageId { get; init; }
    public required int PageNumber { get; init; }
    public required IReadOnlyList<Block> Blocks { get; init; }
    public PageDimensions? Dimensions { get; init; }
}

public sealed class PdfPage : DocumentPage
{
    public required double WidthPoints { get; init; }
    public required double HeightPoints { get; init; }
    public int Rotation { get; init; } = 0;
}

public sealed class ExcelSheet : DocumentPage
{
    public required string SheetName { get; init; }
    public int SheetIndex { get; init; }
}

public sealed class PageDimensions
{
    public required double Width { get; init; }
    public required double Height { get; init; }
    public required string Unit { get; init; }
}

public abstract class Block
{
    public required BlockType Type { get; init; }
    public required Rectangle Bounds { get; init; }
    public Dictionary<string, object> Properties { get; init; } = new();
}

public enum BlockType
{
    Paragraph,
    Heading,
    Table,
    List,
    CodeBlock,
    HorizontalRule,
    Image,
    LossMarker
}

public sealed class ParagraphBlock : Block
{
    public required IReadOnlyList<Inline> Inlines { get; init; }
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;

    public ParagraphBlock() { Type = BlockType.Paragraph; }
}

public sealed class HeadingBlock : Block
{
    public required int Level { get; init; }
    public required IReadOnlyList<Inline> Inlines { get; init; }

    public HeadingBlock() { Type = BlockType.Heading; }
}

public sealed class TableBlock : Block
{
    public required IReadOnlyList<TableRow> Rows { get; init; }
    public required IReadOnlyList<TableColumn> Columns { get; init; }
    public bool HasHeaderRow { get; init; } = true;

    public TableBlock() { Type = BlockType.Table; }
}

public sealed class TableColumn
{
    public required int Index { get; init; }
    public double Width { get; init; }
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;
}

public sealed class TableRow
{
    public required int Index { get; init; }
    public required IReadOnlyList<TableCell> Cells { get; init; }
    public bool IsHeader { get; init; }
}

public sealed class TableCell
{
    public required int ColumnIndex { get; init; }
    public required int RowIndex { get; init; }
    public required IReadOnlyList<Inline> Content { get; init; }
    public int ColSpan { get; init; } = 1;
    public int RowSpan { get; init; } = 1;
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;
    public bool IsHeader { get; init; }
}

public sealed class ListBlock : Block
{
    public required IReadOnlyList<ListItem> Items { get; init; }
    public ListStyle Style { get; init; } = ListStyle.Bullet;
    public int StartNumber { get; init; } = 1;

    public ListBlock() { Type = BlockType.List; }
}

public sealed class ListItem
{
    public required IReadOnlyList<Block> Blocks { get; init; }
    public int Level { get; init; } = 0;
    public string? Marker { get; init; }
}

public enum ListStyle
{
    Bullet,
    Numbered,
    LetteredLower,
    LetteredUpper,
    RomanLower,
    RomanUpper
}

public sealed class CodeBlockBlock : Block
{
    public required string Language { get; init; }
    public required string Content { get; init; }
    public bool IsFenced { get; init; } = true;

    public CodeBlockBlock() { Type = BlockType.CodeBlock; }
}

public sealed class HorizontalRuleBlock : Block
{
    public HorizontalRuleBlock() { Type = BlockType.HorizontalRule; }
}

public sealed class ImageBlock : Block
{
    public required string AltText { get; init; }
    public required string Source { get; init; }
    public string? Title { get; init; }

    public ImageBlock() { Type = BlockType.Image; }
}

public sealed class LossMarkerBlock : Block
{
    public required string Message { get; init; }
    public required LossSeverity Severity { get; init; }

    public LossMarkerBlock() { Type = BlockType.LossMarker; }
}

public enum LossSeverity
{
    Info,
    Warning,
    Error
}

public enum TextAlignment
{
    Left,
    Center,
    Right,
    Justify
}

public abstract class Inline
{
    public InlineType Type { get; init; }
}

public enum InlineType
{
    Text,
    Bold,
    Italic,
    BoldItalic,
    Code,
    Link,
    Image,
    LineBreak,
    SoftBreak
}

public sealed class TextInline : Inline
{
    public required string Content { get; init; }
    public TextStyle Style { get; init; } = TextStyle.Normal;

    public TextInline() { Type = InlineType.Text; }
}

public sealed class BoldInline : Inline
{
    public required IReadOnlyList<Inline> Children { get; init; }
    public BoldInline() { Type = InlineType.Bold; }
}

public sealed class ItalicInline : Inline
{
    public required IReadOnlyList<Inline> Children { get; init; }
    public ItalicInline() { Type = InlineType.Italic; }
}

public sealed class BoldItalicInline : Inline
{
    public required IReadOnlyList<Inline> Children { get; init; }
    public BoldItalicInline() { Type = InlineType.BoldItalic; }
}

public sealed class CodeInline : Inline
{
    public required string Content { get; init; }
    public CodeInline() { Type = InlineType.Code; }
}

public sealed class LinkInline : Inline
{
    public required IReadOnlyList<Inline> Children { get; init; }
    public required string Url { get; init; }
    public string? Title { get; init; }
    public LinkInline() { Type = InlineType.Link; }
}

public sealed class ImageInline : Inline
{
    public required string AltText { get; init; }
    public required string Source { get; init; }
    public string? Title { get; init; }
    public ImageInline() { Type = InlineType.Image; }
}

public sealed class LineBreakInline : Inline
{
    public LineBreakInline() { Type = InlineType.LineBreak; }
}

public sealed class SoftBreakInline : Inline
{
    public SoftBreakInline() { Type = InlineType.SoftBreak; }
}

[Flags]
public enum TextStyle
{
    Normal = 0,
    Bold = 1,
    Italic = 2,
    Underline = 4,
    Strikethrough = 8,
    Superscript = 16,
    Subscript = 32,
    Monospace = 64
}

public readonly struct Rectangle
{
    public readonly double X;
    public readonly double Y;
    public readonly double Width;
    public readonly double Height;

    public Rectangle(double x, double y, double width, double height)
    {
        X = x; Y = y; Width = width; Height = height;
    }

    public double Left => X;
    public double Top => Y;
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;

    public bool Intersects(Rectangle other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    public bool Contains(Point point) =>
        point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

    public override string ToString() => $"Rect({X:F2},{Y:F2} {Width:F2}x{Height:F2})";
}

public readonly struct Point
{
    public readonly double X;
    public readonly double Y;

    public Point(double x, double y) { X = x; Y = y; }
}