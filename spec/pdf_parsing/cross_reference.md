# Cross-Reference (Xref) Specification

> Object lookup table parsing per ISO 32000-1:2008 §7.5.

## Purpose

The cross-reference module provides a mapping from object numbers to their byte offsets in the PDF file. This allows the parser to locate any object by its `(object number, generation number)` pair.

## Two Formats

PDF defines two cross-reference formats:

| Format | Section | Description |
|--------|---------|-------------|
| **Traditional xref** | §7.5.4 | Text-based table with fixed-width rows |
| **Cross-reference stream** | §7.5.8 | Compressed binary stream (PDF 1.5+) |

## Traditional Xref Table (§7.5.4)

### Location

1. Read `startxref` keyword near end of file → gives byte offset of xref.
2. Or scan backward from `%%EOF` for `startxref`.

### Syntax

```
xref
0 6                    ← subsection header: first object number, count
0000000000 65535 f     ← object 0: offset 0, generation 65535, free
0000000009 00000 n     ← object 1: offset 9, generation 0, in-use
0000000074 00000 n     ← object 2: offset 74, generation 0, in-use
0000000120 00000 n     ← object 3: offset 120, generation 0, in-use
0000000265 00000 n     ← object 4: offset 265, generation 0, in-use
0000000388 00000 n     ← object 5: offset 388, generation 0, in-use
```

### Row Format

```
nnnnnnnnnn ggggg n
│           │     │
│           │     └── 'n' (in-use) or 'f' (free)
│           └──────── generation number (5 digits, zero-padded)
└──────────────────── byte offset (10 digits, zero-padded)
```

### Rules

- Exactly 20 bytes per row (including line terminators).
- Line terminators: CR, LF, or CRLF (all equivalent).
- The `f` row for object 0 is always present and always free.
- Multiple subsections allowed (e.g., `0 3` then `5 2`).

## Cross-Reference Stream (§7.5.8)

### Location

- Replaces traditional xref table in PDF 1.5+.
- The `startxref` offset points to a stream object, not a table.
- The stream object's dictionary has `/Type /XRef`.

### Stream Structure

The stream contains a binary table where each row corresponds to one object. The row format depends on the `/W` (widths) array.

#### `/W` Array

```
/W [1 2 1]    ← field widths in bytes: [type(1), field1(2), field2(1)]
```

Three fields per entry:
1. **Type** (1 byte): How to interpret the entry
2. **Field 1**: Meaning depends on type
3. **Field 2**: Meaning depends on type

#### Entry Types

| Type | Field 1 | Field 2 | Description |
|------|---------|---------|-------------|
| 0 | Next free object number | Generation number | Free object |
| 1 | Byte offset | Generation number | Uncompressed object |
| 2 | Object stream number | Index within object stream | Compressed object (in object stream) |

#### `/Size` Key

The total number of entries in the table. Object numbers range from 0 to `Size - 1`.

#### `/Index` Array (Optional)

Specifies subsection boundaries. If absent, objects are contiguous from 0 to `Size - 1`.

```
/Index [0 3 5 2]   ← objects 0-2, then objects 5-6
```

### Decoding the Stream

1. Decompress the stream (usually FlateDecode).
2. Read entries sequentially, field by field, using `/W` widths.
3. Build lookup table: `(object_number, generation) → offset_or_stream_ref`.

## Hybrid Xref (§7.5.5)

A PDF may contain both:
- Traditional xref table (for compatibility)
- Xref stream (for efficiency)

**Rule:** Prefer xref stream if present. Fall back to traditional table.

## Public API

### `XRefTable`

```csharp
public sealed class XRefTable
{
    public int Size { get; }  // Total number of objects

    public XRefEntry? GetEntry(int objectNumber);
    public bool TryGetEntry(int objectNumber, out XRefEntry entry);
    public IEnumerable<XRefEntry> Entries { get; }
}

public readonly struct XRefEntry
{
    public int ObjectNumber { get; }
    public int GenerationNumber { get; }
    public XRefEntryType Type { get; }
    public long ByteOffset { get; }           // For type 1 (uncompressed)
    public int ObjectStreamNumber { get; }    // For type 2 (compressed)
    public int IndexInStream { get; }         // For type 2 (compressed)
    public bool IsInUse { get; }
}

public enum XRefEntryType
{
    Free,           // Type 0
    Uncompressed,   // Type 1
    Compressed      // Type 2
}
```

### `XRefParser`

```csharp
public sealed class XRefParser
{
    public XRefParser(PdfTokenizer tokenizer);

    public XRefTable Parse();
    public XRefTable ParseFromStream(PdfStream xrefStream);
    public XRefTable ParseTraditional();
}
```

## Trailer (§7.5.5)

The trailer provides the root object reference and metadata.

### Traditional Trailer

```
trailer
<<
  /Size 6
  /Root 1 0 R
  /Info 5 0 R
  /ID [(abc...) (def...)]
>>
```

### Xref Stream Dictionary

When using xref streams, the stream object's dictionary serves as the trailer:

```
<<
  /Type /XRef
  /Size 6
  /Root 1 0 R
  /Info 5 0 R
  /W [1 2 1]
  /Length 123
  /Filter /FlateDecode
>>
```

### Required Keys

| Key | Type | Description |
|-----|------|-------------|
| `/Size` | Integer | Total number of objects |
| `/Root` | Indirect reference | Document catalog |

### Optional Keys

| Key | Type | Description |
|-----|------|-------------|
| `/Info` | Indirect reference | Document metadata dictionary |
| `/ID` | Array of two strings | File identifier pair |
| `/Encrypt` | Indirect reference | Encryption dictionary (unsupported) |

## Parser Flow

```
┌─────────────────────────┐
│ 1. Locate startxref      │
│    (scan backward or     │
│     parse trailer)       │
└───────────┬─────────────┘
            │
            ▼
┌─────────────────────────┐
│ 2. Read xref at offset   │
│    - Is it 'xref' kw?   │
│      → traditional table │
│    - Is it an object?    │
│      → xref stream      │
└───────────┬─────────────┘
            │
            ▼
┌─────────────────────────┐
│ 3. Parse xref data       │
│    - Build XRefTable     │
│    - Store entries       │
└───────────┬─────────────┘
            │
            ▼
┌─────────────────────────┐
│ 4. Parse trailer          │
│    - Extract /Root ref   │
│    - Extract /Info ref   │
│    - Store for later     │
└─────────────────────────┘
```

## Error Conditions

| Condition | Behavior |
|-----------|----------|
| Missing `startxref` | Throw `PdfParseException` |
| Invalid xref format | Throw `PdfParseException` |
| Object not in xref | Throw `PdfObjectNotFoundException` |
| Corrupt xref stream | Throw `PdfParseException` |
| Encrypted PDF | Throw `NotSupportedException` |

## Implementation Notes

1. **Backward scanning** — `startxref` is near the end; scan last 1024 bytes.
2. **Incremental updates** — new xref tables may be appended; merge by overwriting.
3. **Generation numbers** — typically 0; track but don't validate aggressively.
4. **Object 0** — always free; used as head of free-object linked list.

## Reference

- ISO 32000-1:2008, §7.5.2 — File trailer
- ISO 32000-1:2008, §7.5.4 — Cross-reference table
- ISO 32000-1:2008, §7.5.5 — Combining cross-reference tables
- ISO 32000-1:2008, §7.5.8 — Cross-reference streams
