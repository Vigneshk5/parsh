# Page / Content Stream Parser Specification

> PDF content stream parsing per ISO 32000-1:2008 §8, §9.

## Purpose

The page parser interprets PDF content streams — sequences of graphics operators — and translates them into the Core IR (Blocks and Inlines). This is the most complex module, as it must:

1. Execute a stack-based operator state machine
2. Track text positioning and font state
3. Group text objects into paragraphs/headings
4. Detect structural elements (tables, lists, code blocks)
5. Maintain reading order

## Page Structure

### Page Dictionary

```
<<
  /Type /Page
  /Parent 1 0 R
  /MediaBox [0 0 612 792]
  /Contents 5 0 R
  /Resources <<
    /Font << /F1 6 0 R >>
    /XObject << ... >>
    /Pattern << ... >>
    /ProcSet [/PDF /Text]
  >>
  /Rotate 0
  /Annots [...]
>>
```

### Page Properties

| Key | Type | Required | Description |
|-----|------|----------|-------------|
| `/Type` | Name | Yes | `/Page` |
| `/Parent` | Reference | Yes | Parent Pages node |
| `/MediaBox` | Array | Yes | Page dimensions `[x y w h]` |
| `/Contents` | Reference or Array | Yes | Content stream(s) |
| `/Resources` | Dictionary | Yes | Fonts, images, patterns |
| `/Rotate` | Integer | No | Rotation in degrees (0, 90, 180, 270) |
| `/CropBox` | Array | No | Visible region (default: MediaBox) |
| `/BleedBox` | Array | No | Bleed region |
| `/TrimBox` | Array | No | Final trim size |
| `/ArtBox` | Array | No | Meaningful content region |

### Multiple Content Streams

If `/Contents` is an array, concatenate streams in order:

```
/Contents [5 0 R 6 0 R 7 0 R]
```

Decode each stream and concatenate the decoded bytes.

## Content Stream Operators

PDF content streams are imperative programs with a stack-based machine. Operators consume operands from the stack.

### Graphics State Operators

| Operator | Operands | Description |
|----------|----------|-------------|
| `q` | — | Push graphics state |
| `Q` | — | Pop graphics state |
| `cm` | a b c d e f | Concat matrix to CTM |
| `w` | lineWidth | Set line width |
| `J` | lineCap | Set line cap style |
| `j` | lineJoin | Set line join style |
| `M` | miterLimit | Set miter limit |
| `d` | dashArray dashPhase | Set dash pattern |
| `gs` | dictName | Set graphics state from dict |

### Coordinate Transformation

| Operator | Operands | Description |
|----------|----------|-------------|
| `cm` | a b c d e f | Multiply CTM by matrix |

### Path Construction

| Operator | Operands | Description |
|----------|----------|-------------|
| `m` | x y | Move to |
| `l` | x y | Line to |
| `c` | x1 y1 x2 y2 x3 y3 | Cubic Bézier |
| `v` | x2 y2 x3 y3 | Cubic Bézier (initial slope = current) |
| `y` | x1 y1 x3 y3 | Cubic Bézier (final slope = endpoint) |
| `h` | — | Close path |
| `re` | x y w h | Rectangle |

### Path Painting

| Operator | Operands | Description |
|----------|----------|-------------|
| `S` | — | Stroke path |
| `s` | — | Close and stroke |
| `f` | — | Fill (nonzero winding) |
| `F` | — | Fill (nonzero winding, legacy) |
| `f*` | — | Fill (evenodd) |
| `B` | — | Fill and stroke |
| `b` | — | Close, fill, and stroke |
| `n` | — | End path (no fill/stroke) |

### Clipping

| Operator | Operands | Description |
|----------|----------|-------------|
| `W` | — | Clip (nonzero) |
| `W*` | — | Clip (evenodd) |

### Text Operators

| Operator | Operands | Description |
|----------|----------|-------------|
| `BT` | — | Begin text object |
| `ET` | — | End text object |
| `Tf` | font size | Set font and size |
| `Td` | tx ty | Move text position |
| `TD` | tx ty | Move text position, set leading |
| `Tm` | a b c d e f | Set text matrix |
| `T*` | — | Move to start of next line |
| `Tj` | string | Show text |
| `TJ` | array | Show text with individual positioning |
| `'` | string | Move to next line and show text |
| `"` | aw ac string | Set word/char spacing, move, show |
| `Tz` | horizontalScaling | Set horizontal scaling |
| `TL` | leading | Set text leading |
| `Tr` | renderMode | Set text rendering mode |
| `Ts` | rise | Set text rise |

### Color Operators

| Operator | Operands | Description |
|----------|----------|-------------|
| `CS` | name | Set color space (stroke) |
| `cs` | name | Set color space (non-stroke) |
| `SC` | c1 c2 ... | Set color (stroke) |
| `sc` | c1 c2 ... | Set color (non-stroke) |
| `SCN` | c1 c2 ... | Set color (stroke, extended) |
| `scn` | c1 c2 ... | Set color (non-stroke, extended) |
| `G` | gray | Set gray color (stroke) |
| `g` | gray | Set gray color (non-stroke) |
| `RG` | r g b | Set RGB color (stroke) |
| `rg` | r g b | Set RGB color (non-stroke) |
| `K` | c m y k | Set CMYK color (stroke) |
| `k` | c m y k | Set CMYK color (non-stroke) |

### XObject Operators

| Operator | Operands | Description |
|----------|----------|-------------|
| `Do` | name | Invoke named XObject (image, form) |

### Inline Image Operators

| Operator | Operands | Description |
|----------|----------|-------------|
| `BI` | — | Begin inline image |
| `ID` | — | Begin inline image data |
| `EI` | — | End inline image |

## Text State Machine

The text operators maintain this state:

```csharp
public sealed class TextState
{
    public PdfFont? CurrentFont { get; set; }
    public double FontSize { get; set; }
    public double TextLeading { get; set; }
    public double HorizontalScaling { get; set; }  // Default: 100%
    public double TextRise { get; set; }
    public int RenderMode { get; set; }
    public TextMatrix Matrix { get; set; }
    public TextMatrix LineMatrix { get; set; }
}
```

### Text Matrix

The text matrix transforms character coordinates to user space:

```
[a b 0]
[c d 0]
[e f 1]
```

- `Td tx ty`: Updates `e` and `f` of line matrix
- `Tm a b c d e f`: Sets text matrix directly
- `T*`: Moves to next line using leading

### Text Positioning

1. `BT` — Save current graphics state, initialize text matrix
2. `Tf font size` — Set current font
3. `Td tx ty` / `Tm ...` — Position text
4. `Tj string` / `TJ array` — Render text at current position
5. `ET` — Finalize text object

## State Machine Structure

```
┌─────────────────────────────────────────────────────┐
│                  Graphics State Stack                │
│   ┌─────────────────────────────────────────────┐   │
│   │ CTM, Fill Color, Stroke Color, Line Width,  │   │
│   │ Clipping Path, ...                          │   │
│   └─────────────────────────────────────────────┘   │
│   q → push    Q → pop                               │
└─────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────┐
│                  Text State                          │
│   ┌─────────────────────────────────────────────┐   │
│   │ Font, FontSize, Leading, TextMatrix,         │   │
│   │ LineMatrix, HorizontalScaling, TextRise      │   │
│   └─────────────────────────────────────────────┘   │
│   BT → begin    ET → end                            │
│   Tf → set font  Td/Tm → position                   │
│   Tj/TJ → show text                                 │
└─────────────────────────────────────────────────────┘
```

## Text Extraction Flow

```
Content Stream Bytes
        │
        ▼
┌─────────────────────┐
│ Operator Tokenizer   │  ← Parse operators and operands
└──────────┬──────────┘
           │
           ▼
┌─────────────────────┐
│ State Machine        │  ← Execute operators, track state
│ (q/Q, BT/ET, etc.)  │
└──────────┬──────────┘
           │
           ▼
┌─────────────────────┐
│ Text Objects         │  ← Collect text spans with position/font
│ (span, x, y, font)  │
└──────────┬──────────┘
           │
           ▼
┌─────────────────────┐
│ Block Builder        │  ← Group spans into paragraphs/headings
│ (spatial clustering) │
└──────────┬──────────┘
           │
           ▼
┌─────────────────────┐
│ Blocks + Inlines     │  ← Core IR output
└─────────────────────┘
```

## Block Detection Heuristics

### Paragraph Detection

1. Collect consecutive text spans with similar baseline Y.
2. Spans within a vertical tolerance (e.g., ±2pt) are same line.
3. Lines with small gap between them are same paragraph.
4. Large vertical gap → new paragraph.

### Heading Detection

- **Font size heuristic:** If font size ≥ 1.5× body size → heading.
- **Bold heuristic:** If font is bold (via font name or flags) → heading.
- **Level:** Map font sizes to H1-H6 (relative sizing).

### Table Detection

1. Identify text spans on a grid pattern.
2. Regular horizontal/vertical alignment → candidate table.
3. Header row detection: first row with bold or different styling.
4. Column detection: vertical alignment of text spans.

### List Detection

- Bullet detection: spans starting with `•`, `–`, `■`, etc.
- Number detection: spans starting with `1.`, `2.`, `a.`, `i.`, etc.
- Indentation: consistent left offset → nested list.

### Code Block Detection

- **Font heuristic:** Monospace font (Courier, Consolas, etc.).
- **Content heuristic:** High density of special characters, keywords.
- **Spacing:** Consistent line spacing, no paragraph indentation.

## Reading Order

PDF content streams do not guarantee reading order. The parser must:

1. Sort text objects by Y coordinate (top to bottom).
2. For multi-column layouts, detect columns by X clustering.
3. Within each column, sort by Y coordinate.
4. Handle overlays and form fields.

### Column Detection Algorithm

1. Collect all text span X coordinates.
2. Cluster X values (e.g., using vertical gap analysis).
3. Large X gap → column boundary.
4. Sort columns left to right.
5. Within each column, sort top to bottom.

## Public API

### `PageParser`

```csharp
public sealed class PageParser
{
    public PageParser(PdfObjectParser objectParser, TextDecoder textDecoder);

    public PdfPage ParsePage(PdfDictionary pageDict);
    public IReadOnlyList<Block> ParseContentStream(PdfStream contentStream, PdfDictionary resources);
    public IReadOnlyList<Block> ParseMultipleContentStreams(
        IReadOnlyList<PdfStream> streams, PdfDictionary resources);
}
```

### `ContentStreamParser`

```csharp
public sealed class ContentStreamParser
{
    public ContentStreamParser(TextDecoder textDecoder);

    public IReadOnlyList<TextObject> ExtractTextObjects(ReadOnlySpan<byte> contentBytes);
    public GraphicsState GetCurrentState();
    public IReadOnlyList<Operator> ParseOperators(ReadOnlySpan<byte> contentBytes);
}
```

### `TextObject`

```csharp
public sealed class TextObject
{
    public string Text { get; }
    public double X { get; }
    public double Y { get; }
    public double Width { get; }
    public double Height { get; }
    public string FontName { get; }
    public double FontSize { get; }
    public TextStyle Style { get; }
    public Rectangle Bounds { get; }
}
```

### `Operator`

```csharp
public sealed class Operator
{
    public string Name { get; }
    public IReadOnlyList<PdfObject> Operands { get; }
    public long Position { get; }
}
```

## Error Conditions

| Condition | Behavior |
|-----------|----------|
| Unterminated text object (missing `ET`) | Auto-terminate at end of stream |
| Unknown operator | Skip silently (forward compatibility) |
| Stack underflow | Emit `LossMarkerBlock` with `LossSeverity.Warning` |
| Invalid matrix | Emit `LossMarkerBlock` with `LossSeverity.Warning` |
| Missing font resource | Emit `LossMarkerBlock` with `LossSeverity.Error` |
| Image XObject in text mode | Skip (images handled separately) |

## Implementation Notes

1. **Operator tokenizer** — separate from main PDF tokenizer; content streams have simpler grammar.
2. **State stack** — graphics state stack has implementation limit (e.g., 32 levels).
3. **Text matrix precision** — use `double` for matrix calculations.
4. **Spatial clustering** — use tolerance-based grouping for text spans.
5. **Column detection** — heuristic-based; may produce incorrect results for complex layouts.

## Reference

- ISO 32000-1:2008, §8.2 — Graphics state
- ISO 32000-1:2008, §8.3 — Coordinate systems and matrices
- ISO 32000-1:2008, §8.4 — Paths
- ISO 32000-1:2008, §8.5 — Filling strokes
- ISO 32000-1:2008, §8.6 — Clipping paths
- ISO 32000-1:2008, §9.2 — Text objects
- ISO 32000-1:2008, §9.3 — Text state
- ISO 32000-1:2008, §9.4 — Text positioning
- ISO 32000-1:2008, §9.5 — Text rendering
- ISO 32000-1:2008, §9.6 — Extraction of text content
