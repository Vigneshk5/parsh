# PDF Tokenizer Specification

> Lexical analysis of PDF byte streams per ISO 32000-1:2008 §7.2.

## Purpose

The tokenizer converts raw PDF bytes into a stream of typed tokens. It handles:
- Whitespace skipping
- Comment detection (for error recovery)
- Literal string parsing (with escape sequences)
- Hex string parsing
- Name object parsing (with `#XX` hex escapes)
- Number parsing (integer and real)
- Keyword/operator detection

## Token Types

| Token Type | Example | Description |
|------------|---------|-------------|
| `Integer` | `42`, `-17` | Signed integer number |
| `Real` | `3.14`, `-2.0`, `.5` | Floating-point number |
| `String` | `(Hello\nWorld)` | Literal string with escape sequences |
| `HexString` | `<48656C6C6F>` | Hex-encoded string |
| `Name` | `/Type`, `/Font` | Name object (starts with `/`) |
| `BeginArray` | `[` | Array open delimiter |
| `EndArray` | `]` | Array close delimiter |
| `BeginDictionary` | `<<` | Dictionary open delimiter |
| `EndDictionary` | `>>` | Dictionary close delimiter |
| `BeginStream` | `stream` keyword | Start of stream data |
| `EndStream` | `endstream` keyword | End of stream data |
| `Keyword` | `true`, `false`, `null` | Boolean and null literals |
| `Operator` | `Tf`, `Td`, `TJ` | Content stream operator |
| `Comment` | `%...` | PDF comment (ignored in normal parsing) |
| `EndOfFile` | — | Sentinel for end of input |

## Whitespace Characters (ISO 32000-1 §7.2.2)

| Byte | Name |
|------|------|
| 0x00 | NUL |
| 0x09 | TAB |
| 0x0A | LINE FEED (LF) |
| 0x0C | FORM FEED (FF) |
| 0x0D | CARRIAGE RETURN (CR) |
| 0x20 | SPACE |

**Rule:** Between any two tokens, one or more whitespace characters may appear. Whitespace is required between tokens that could otherwise be confused (e.g., two names).

## Delimiters (ISO 32000-1 §7.2.3)

| Byte | Name | Meaning |
|------|------|---------|
| 0x28 | LEFT PARENTHESIS | Start of literal string |
| 0x29 | RIGHT PARENTHESIS | End of literal string |
| 0x3C | LESS-THAN SIGN | Start of hex string or `<<` |
| 0x3E | GREATER-THAN SIGN | End of hex string or `>>` |
| 0x5B | LEFT SQUARE BRACKET | Start of array |
| 0x5D | RIGHT SQUARE BRACKET | End of array |
| 0x7B | LEFT CURLY BRACKET | Reserved (unused) |
| 0x7D | RIGHT CURLY BRACKET | Reserved (unused) |
| 0x2F | SOLIDUS | Start of name object |

## Literal String Parsing (§7.2.4)

```
(Hello\nWorld\(nested\))
```

### Escape Sequences

| Sequence | Meaning |
|----------|---------|
| `\n` | LINE FEED (0x0A) |
| `\r` | CARRIAGE RETURN (0x0D) |
| `\t` | HORIZONTAL TAB (0x09) |
| `\b` | BACKSPACE (0x08) |
| `\f` | FORM FEED (0x0C) |
| `\\` | REVERSE SOLIDUS (0x5C) |
| `\(` | LEFT PARENTHESIS (0x28) |
| `\)` | RIGHT PARENTHESIS (0x29) |
| `\ddd` | Character code (octal, 1-3 digits) |

### Balanced Parentheses

- Parentheses must be balanced: `(a(b)c)` is valid.
- Track nesting depth: increment on `(`, decrement on `)`.
- Escape sequences inside strings are decoded, but balanced-paren counting happens on raw bytes.

### Token Value

The token's value is the decoded string (bytes after escape processing), stored as a `ReadOnlyMemory<byte>` or `byte[]`.

## Hex String Parsing (§7.2.5)

```
<48656C6C6F>
```

### Rules

- Enclosed in `<` and `>`.
- Contains hex digits (0-9, a-f, A-F).
- Whitespace between hex digits is ignored.
- Odd number of hex digits: last nibble treated as `0` (e.g., `<901A0>` → `0x90 0x10 0x00`).
- Case-insensitive.

## Name Object Parsing (§7.2.2)

```
/Type
/Font
/FirstChar
```

### Rules

- Begins with `/` (0x2F).
- Ends at whitespace, delimiter, or EOF.
- Maximum 127 characters (implementation limit).
- `#XX` sequences are hex escapes for arbitrary bytes:
  - `#20` → SPACE (0x20)
  - `#2F` → SOLIDUS (0x2F)
  - `##` → literal `#` (unusual but valid)

### Token Value

The decoded name as a string (e.g., `"Type"`, `"Font"`, `"FirstChar"`).

## Number Parsing (§7.2.3)

### Integer

```
42
-17
+5
```

- Optional sign (`+` or `-`).
- One or more decimal digits.
- No decimal point.

### Real

```
3.14
-2.0
.5
-.25
```

- Optional sign.
- At least one of: digit sequence before `.`, `.`, digit sequence after `.`.
- Must contain a `.` to be a real.

### Token Discrimination

- If the token contains a `.`, it is `Real`.
- Otherwise, it is `Integer`.

## Keyword Parsing (§7.2.2)

Keywords are sequences of bytes that are not:
- Whitespace
- Delimiters
- Name start (`/`)

### PDF Keywords

| Keyword | Token Type | Context |
|---------|------------|---------|
| `true` | Boolean | Object |
| `false` | Boolean | Object |
| `null` | Null | Object |
| `obj` | Object start | Body |
| `endobj` | Object end | Body |
| `R` | Indirect reference | Body |
| `xref` | Xref table start | Cross-reference |
| `startxref` | Xref offset | Trailer |
| `%%EOF` | End of file | Trailer |
| `stream` | Stream start | After `stream` keyword |
| `endstream` | Stream end | After stream data |
| `trailer` | Trailer start | After xref |
| `beginbfchar` | CMap | Text decoding |
| `endbfchar` | CMap | Text decoding |
| `beginbfrange` | CMap | Text decoding |
| `endbfrange` | CMap | Text decoding |
| `beginchar` | CMap (legacy) | Text decoding |
| `endchar` | CMap (legacy) | Text decoding |

### Content Stream Operators

Content streams use operators (two-letter codes like `Tf`, `Td`, `TJ`). These are parsed by the `ContentStreamTokenizer`, not the main `PdfTokenizer`. See `page_parser.md` for operator details.

## Public API

### `PdfTokenizer`

```csharp
public sealed class PdfTokenizer
{
    public PdfTokenizer(ReadOnlyMemory<byte> data);
    public PdfTokenizer(Stream stream);

    public Token ReadToken();
    public Token PeekToken();
    public void SkipWhitespace();
    public void Reset(long position);

    // Position tracking
    public long Position { get; }
    public int Line { get; }
    public int Column { get; }
}
```

### `Token`

```csharp
public readonly struct Token
{
    public TokenType Type { get; }
    public ReadOnlyMemory<byte> RawValue { get; }
    public long Position { get; }  // Byte offset in source
    public int Line { get; }
    public int Column { get; }

    // Convenience decoders
    public string AsString() => ...;      // For Name, Keyword
    public int AsInteger() => ...;        // For Integer
    public double AsReal() => ...;        // For Real
    public byte[] AsHexString() => ...;   // For HexString
    public byte[] AsLiteralString() => ...; // For String
}

public enum TokenType
{
    Integer, Real, String, HexString, Name,
    BeginArray, EndArray, BeginDictionary, EndDictionary,
    BeginStream, EndStream, Keyword, Comment, EndOfFile
}
```

## Error Conditions

| Condition | Behavior |
|-----------|----------|
| Unterminated string | Throw `PdfTokenException` with position |
| Invalid hex digit | Throw `PdfTokenException` |
| Invalid octal escape | Throw `PdfTokenException` |
| Unbalanced parentheses | Throw `PdfTokenException` |
| Name too long (>127 chars) | Throw `PdfTokenException` |
| Invalid `#XX` escape | Throw `PdfTokenException` |

## Implementation Notes

1. **Single-pass forward scan** — no backtracking required for standard PDF.
2. **Byte-oriented** — tokens reference raw bytes; decoding happens in ObjectParser/TextDecoder.
3. **Position tracking** — every token records its source position for error reporting.
4. **Encoding** — tokenizer operates on raw bytes (PDF is ASCII-superset); string decoding is deferred.

## Reference

- ISO 32000-1:2008, §7.2.2 — Character set
- ISO 32000-1:2008, §7.2.3 — Delimiters and comments
- ISO 32000-1:2008, §7.2.4 — Literal strings
- ISO 32000-1:2008, §7.2.5 — Hex strings
- ISO 32000-1:2008, §7.2.6 — Name objects
- ISO 32000-1:2008, §7.2.7 — Numeric objects
