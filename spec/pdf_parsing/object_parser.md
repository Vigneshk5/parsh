# PDF Object Parser Specification

> PDF object model parsing per ISO 32000-1:2008 §7.3.

## Purpose

The object parser converts tokenized PDF data into a typed object model. It resolves indirect references, parses dictionaries, arrays, streams, and constructs the in-memory representation used by the rest of the parser.

## PDF Object Types

| Type | Example | Description |
|------|---------|-------------|
| **Boolean** | `true`, `false` | Logical values |
| **Integer** | `42`, `-17` | 32-bit signed integer |
| **Real** | `3.14`, `.5` | 64-bit double-precision float |
| **String** | `(Hello)` | Byte string |
| **Name** | `/Type` | Name object (interned string) |
| **Array** | `[1 2 3]` | Ordered collection |
| **Dictionary** | `<< /Key value >>` | Key-value map |
| **Stream** | `<< ... >>stream...endstream` | Dictionary + byte data |
| **Null** | `null` | Null value |
| **Indirect reference** | `5 0 R` | Reference to object 5, gen 0 |
| **Indirect object** | `5 0 obj...endobj` | Object definition |

## Object Model (C# Types)

### Base

```csharp
public abstract class PdfObject { }

public sealed class PdfBoolean : PdfObject
{
    public bool Value { get; }
}

public sealed class PdfInteger : PdfObject
{
    public long Value { get; }
}

public sealed class PdfReal : PdfObject
{
    public double Value { get; }
}

public sealed class PdfString : PdfObject
{
    public byte[] Value { get; }       // Raw bytes (after escape decoding)
    public string AsUtf8() => ...;     // Decoded as UTF-8 (with fallback)
}

public sealed class PdfName : PdfObject
{
    public string Value { get; }       // Decoded name (e.g., "Type")
}

public sealed class PdfArray : PdfObject
{
    public IReadOnlyList<PdfObject> Elements { get; }
}

public sealed class PdfDictionary : PdfObject
{
    public IReadOnlyDictionary<PdfName, PdfObject> Entries { get; }

    // Convenience accessors
    public PdfObject? Get(PdfName key);
    public PdfName? GetName(PdfName key);
    public PdfInteger? GetInteger(PdfName key);
    public PdfReal? GetReal(PdfName key);
    public PdfString? GetString(PdfName key);
    public PdfArray? GetArray(PdfName key);
    public PdfDictionary? GetDictionary(PdfName key);
    public PdfStream? GetStream(PdfName key);
    public bool GetBool(PdfName key, bool defaultValue = false);
    public int GetInt(PdfName key, int defaultValue = 0);
}

public sealed class PdfStream : PdfObject
{
    public PdfDictionary Dictionary { get; }
    public byte[] RawData { get; }     // Raw stream bytes (before decompression)

    public byte[] GetData();           // Decompressed data
    public byte[] GetData(PdfDictionary filters); // Decompress with specific filters
}

public sealed class PdfNull : PdfObject
{
    public static PdfNull Instance { get; }
}

public sealed class PdfIndirectReference : PdfObject
{
    public int ObjectNumber { get; }
    public int GenerationNumber { get; }
}

public sealed class PdfIndirectObject : PdfObject
{
    public int ObjectNumber { get; }
    public int GenerationNumber { get; }
    public PdfObject Value { get; }
}
```

## Indirect Object Resolution

### Resolution Flow

```
┌──────────────────────┐
│ PdfIndirectReference  │
│ (5 0 R)              │
└──────────┬───────────┘
           │
           ▼
┌──────────────────────┐
│ XRefTable.GetEntry(5)│
│ → ByteOffset = 265   │
└──────────┬───────────┘
           │
           ▼
┌──────────────────────┐
│ Seek to 265           │
│ Parse: 5 0 obj       │
│   << /Type /Page >>  │
│ endobj                │
└──────────┬───────────┘
           │
           ▼
┌──────────────────────┐
│ Return PdfDictionary  │
│ (the resolved object) │
└──────────────────────┘
```

### Caching

- Resolved objects are cached in a `Dictionary<(int objNum, int genNum), PdfObject>`.
- Subsequent references to the same object return the cached value.
- Prevents infinite loops from circular references.

### Circular Reference Detection

- Track objects currently being resolved (a `HashSet`).
- If an object is encountered while already being resolved, throw `PdfCircularReferenceException`.

## Dictionary Parsing

### Syntax

```
<<
  /Type /Catalog
  /Pages 2 0 R
  /Metadata 3 0 R
>>
```

### Rules

- Keys must be `PdfName`.
- Values can be any PDF object type.
- Keys are unique within a dictionary (last value wins if duplicated).
- Dictionary keys are case-sensitive (`/Type` ≠ `/type`).

### Common Dictionary Types

| Dictionary Type | Key | Description |
|----------------|-----|-------------|
| Catalog | `/Type /Catalog` | Root of document |
| Pages | `/Type /Pages` | Page tree node |
| Page | `/Type /Page` | Single page |
| Font | `/Type /Font` | Font descriptor |
| Content stream | (no Type key) | Contains operators |

## Array Parsing

### Syntax

```
[1 0 R /Helv 12 Tf]
```

### Rules

- Elements can be any PDF object type.
- Elements are separated by whitespace (not commas).
- No trailing commas.
- Heterogeneous arrays are allowed.

## Stream Parsing

### Syntax

```
<<
  /Length 42
  /Filter /FlateDecode
  /DecodeParms << /Predictor 12 /Columns 80 >>
>>
stream
... raw bytes ...
endstream
```

### Stream Dictionary Keys

| Key | Type | Required | Description |
|-----|------|----------|-------------|
| `/Length` | Integer | Yes | Byte length of raw stream data |
| `/Filter` | Name or Array | No | Decompression filter(s) |
| `/DecodeParms` | Dictionary | No | Filter parameters |
| `/F` | Name or Array | No | File specification (external streams) |

### Decompression Filters (§7.4)

| Filter | Name | Description |
|--------|------|-------------|
| `/FlateDecode` | zlib/DEFLATE | Most common; compress with zlib |
| `/LZWDecode` | LZW | Legacy; rarely used |
| `/ASCII85Decode` | ASCII85 | Base-85 encoding |
| `/ASCIIHexDecode` | ASCIIHex | Hex encoding |
| `/RunLengthDecode` | RLE | Simple run-length |
| `/CCITTFaxDecode` | CCITT | Fax encoding (images only) |
| `/JBIG2Decode` | JBIG2 | Bi-level images (images only) |
| `/DCTDecode` | DCT/JPEG | JPEG images (images only) |
| `/JPXDecode` | JPEG2000 | JPEG2000 images (images only) |

**Scope:** Only `/FlateDecode`, `/ASCII85Decode`, `/ASCIIHexDecode`, and `/RunLengthDecode` are in scope for text-layer PDF parsing. Image-specific filters are out of scope.

### Multiple Filters

If `/Filter` is an array, apply filters in order:

```
[/ASCII85Decode /FlateDecode]
```

1. Decode ASCII85 first.
2. Then decompress DEFLATE.

## Indirect Reference Parsing

### Syntax

```
5 0 R        ← indirect reference
5 0 obj      ← indirect object definition
```

### Rules

- Reference: `<obj_number> <gen_number> R`
- Object definition: `<obj_number> <gen_number> obj <value> endobj`
- Generation numbers are typically 0.
- References are resolved lazily (on demand).

## Public API

### `PdfObjectParser`

```csharp
public sealed class PdfObjectParser
{
    public PdfObjectParser(PdfTokenizer tokenizer, XRefTable xrefTable);

    public PdfObject ParseObject();
    public PdfIndirectObject ParseIndirectObject();
    public PdfDictionary ParseDictionary();
    public PdfArray ParseArray();
    public PdfStream ParseStream(PdfDictionary streamDictionary);
    public PdfObject ResolveReference(PdfIndirectReference reference);
}
```

## Error Conditions

| Condition | Behavior |
|-----------|----------|
| Missing `/Length` in stream | Throw `PdfParseException` |
| Unknown filter | Emit `LossMarkerBlock` with `LossSeverity.Warning` |
| Circular reference | Throw `PdfCircularReferenceException` |
| Object not found in xref | Throw `PdfObjectNotFoundException` |
| Truncated dictionary/array | Throw `PdfParseException` |
| Invalid filter parameters | Throw `PdfParseException` |

## Implementation Notes

1. **Lazy resolution** — indirect references are resolved on demand, not eagerly.
2. **Stream data caching** — decompressed stream data is cached after first access.
3. **Name interning** — frequently used names (`/Type`, `/Font`, `/Page`) are interned to reduce allocations.
4. **Immutable objects** — all parsed objects are immutable after construction.
5. **Thread safety** — `PdfObjectParser` is not thread-safe; use one per parse operation.

## Reference

- ISO 32000-1:2008, §7.3 — Objects
- ISO 32000-1:2008, §7.3.2 — Boolean objects
- ISO 32000-1:2008, §7.3.3 — Numeric objects
- ISO 32000-1:2008, §7.3.4 — String objects
- ISO 32000-1:2008, §7.3.5 — Name objects
- ISO 32000-1:2008, §7.3.6 — Array objects
- ISO 32000-1:2008, §7.3.7 — Dictionary objects
- ISO 32000-1:2008, §7.3.8 — Stream objects
- ISO 32000-1:2008, §7.3.10 — Indirect objects
