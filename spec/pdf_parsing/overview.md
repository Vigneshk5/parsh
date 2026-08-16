# PDF Parsing Module — Overview

> Specification for `Parsh/Pdf/` — a from-scratch PDF parser per ISO 32000-1/-2.

## Scope

| Aspect | Detail |
|--------|--------|
| **Standard** | ISO 32000-1:2008 (PDF 1.7), ISO 32000-2:2020 (PDF 2.0) |
| **Input** | Text-layer PDF files (Word, Chrome, LaTeX, etc.) |
| **Output** | `ParsedDocument` (Core IR) → CommonMark markdown |
| **Out of scope** | Scanned PDFs (no text layer), encrypted PDFs, XFA forms |

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                      PdfParser.cs                            │
│                  (Public entry point)                        │
│                                                              │
│   Parse(string path) → ParsedDocument                        │
│   Parse(Stream stream) → ParsedDocument                      │
└─────────────────────────┬───────────────────────────────────┘
                          │
                          ▼
┌─────────────────────────────────────────────────────────────┐
│                    Internal Pipeline                         │
│                                                              │
│  1. Tokenizer        → Token stream                         │
│  2. CrossReference   → Object lookup table                  │
│  3. ObjectParser     → PDF object model                     │
│  4. TextDecoder      → CMap/ToUnicode → Unicode strings     │
│  5. PageParser       → Content streams → Blocks/Inlines     │
│  6. MetadataExtractor → DocumentMetadata                    │
└─────────────────────────────────────────────────────────────┘
```

## Module Responsibilities

| Module | File(s) | Responsibility |
|--------|---------|----------------|
| `Tokenizer/` | `PdfTokenizer.cs`, `Token.cs` | Lexical analysis of PDF byte stream into tokens |
| `CrossReference/` | `XRefTable.cs`, `XRefStream.cs`, `XRefParser.cs` | Resolve object locations (traditional xref tables + modern xref streams) |
| `ObjectParser/` | `PdfObject.cs`, `PdfDictionary.cs`, `PdfArray.cs`, `PdfStream.cs`, `PdfIndirectObject.cs` | Parse PDF objects: booleans, numbers, strings, names, arrays, dictionaries, streams |
| `TextDecoder/` | `CMapParser.cs`, `FontDecoder.cs`, `ToUnicodeDecoder.cs` | Decode text from character codes to Unicode using CMap fonts and ToUnicode CMaps |
| `PageParser/` | `ContentStreamParser.cs`, `OperatorExecutor.cs` | Parse content stream operators and emit Blocks/Inlines |
| `PdfParser.cs` | `PdfParser.cs` | Public facade: orchestrates pipeline, produces `ParsedDocument` |

## PDF File Structure

A PDF file has this physical structure:

```
┌────────────────────────────┐
│  Header (%PDF-1.7)         │  ← Version identifier
├────────────────────────────┤
│  Body                       │  ← Objects (dictionaries, streams, etc.)
│   ├── Catalog (root)        │
│   ├── Pages tree            │
│   ├── Page objects          │
│   ├── Content streams       │
│   ├── Font resources        │
│   └── CMap data             │
├────────────────────────────┤
│  Cross-reference table     │  ← Object offset/index lookup
│  (or xref stream)          │
├────────────────────────────┤
│  Trailer                   │  ← Root reference, metadata
│  (or xref stream dict)     │
└────────────────────────────┘
```

## Parsing Pipeline

### Phase 1: File Discovery

1. Read file header to confirm `%PDF-` signature
2. Locate xref (search backward for `startxref` or parse xref stream)
3. Build cross-reference lookup table

### Phase 2: Object Resolution

1. Traverse from root `/Type /Catalog`
2. Resolve `/Pages` page tree
3. For each page: resolve `/Contents` content stream(s)
4. Resolve `/Resources` → `/Font` dictionary for text decoding

### Phase 3: Content Parsing

1. Decode content stream (may be FlateDecode compressed)
2. Tokenize content stream operators
3. Execute operator state machine (text mode, graphics mode)
4. Emit Blocks/Inlines per operator sequence

### Phase 4: Output Assembly

1. Build `PdfPage` objects with dimensions and rotation
2. Populate `DocumentMetadata` from document info dictionary
3. Assemble `ParsedDocument` with all pages

## Error Handling

| Condition | Behavior |
|-----------|----------|
| Missing xref | Throw `PdfParseException` with offset context |
| Corrupt object | Emit `LossMarkerBlock` with `LossSeverity.Warning` |
| Unsupported feature | Emit `LossMarkerBlock` with `LossSeverity.Info` |
| Encrypted PDF | Throw `NotSupportedException` with clear message |
| Malformed stream | Throw `PdfParseException` with stream context |

## Key Design Decisions

| # | Decision | Rationale |
|---|----------|-----------|
| 1 | Linear parsing (no seek-back) | Memory-efficient; PDF is designed for sequential reading |
| 2 | Lazy object resolution | Don't parse objects until needed; avoids unused resource parsing |
| 3 | Operator state machine | Content streams are imperative programs; state machine is natural fit |
| 4 | Loss markers over silent loss | Constitution §4: honest degradation |

## Reference

- ISO 32000-1:2008, Section 7 (Syntax) — file structure, objects, content streams
- ISO 32000-1:2008, Section 9 (Transparency) — not in scope
- ISO 32000-1:2008, Section 10 (Fonts) — text decoding
- ISO 32000-1:2008, Section 14 (Filters) — stream decompression
