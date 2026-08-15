# Parsh — Architecture

> A from-scratch C# library that parses PDF, XLSX, and XLS files into LLM-friendly CommonMark markdown.

## Project Overview

| Aspect | Detail |
|--------|--------|
| **Language** | C# (.NET 10.0) |
| **Type** | Class library (no entry point / CLI / web server) |
| **Dependencies** | Zero NuGet packages. BCL allowed only for ZIP and text encodings. |
| **Standards** | ISO 32000 (PDF), ECMA-376 (XLSX), BIFF8 (XLS) |

---

## Folder Structure

```
parsh/
├── architecture.md            # This file
├── README.md
├── .gitignore
├── spec/
│   └── constitution.md        # Governing architectural principles & decisions register
│
└── Parsh/                     # Main C# project root
    ├── Parsh.csproj           # Project file (net10.0, nullable, implicit usings)
    │
    ├── Core/                  # Domain model — the intermediate representation
    │   └── DocumentModel.cs   # ParsedDocument, Blocks, Inlines, geometry types
    │
    ├── Pdf/                   # PDF parser (planned — ISO 32000-1/-2)
    │   └── .gitkeep
    │
    ├── Excel/                 # Excel parsers
    │   ├── Xlsx/              # XLSX parser (planned — ECMA-376 / OOXML)
    │   │   └── .gitkeep
    │   └── Xls/               # XLS parser (planned — BIFF8)
    │       └── .gitkeep
    │
    ├── Markdown/              # Markdown writer (planned — CommonMark output)
    │   └── .gitkeep
    │
    └── Tests/                 # Test project
        └── Fixtures/          # Real minimal files + expected markdown output
            └── .gitkeep
```

---

## Module Responsibilities

### `Core/` — Domain Model

**File:** `Core/DocumentModel.cs` (313 lines, currently the only source file)

Defines the **intermediate representation** (IR) that all parsers produce and the markdown writer consumes. This IR decouples format-specific parsing from output generation.

#### Document Level

| Type | Purpose |
|------|---------|
| `ParsedDocument` | Top-level container. Title, list of `DocumentPage`s, `DocumentMetadata`. |
| `DocumentMetadata` | Author, Creator, Producer, dates, Subject, Keywords. |

#### Page Level (format-specific subclasses)

| Type | Purpose |
|------|---------|
| `DocumentPage` (abstract) | Base: PageId, PageNumber, list of `Block`s, optional `PageDimensions`. |
| `PdfPage` | PDF-specific: WidthPoints, HeightPoints, Rotation. |
| `ExcelSheet` | Excel-specific: SheetName, SheetIndex. |
| `PageDimensions` | Width, Height, Unit. |

#### Block Level (structural elements within a page)

| Type | Purpose |
|------|---------|
| `Block` (abstract) | Base: `BlockType` enum, `Rectangle` bounds, `Properties` dict. |
| `ParagraphBlock` | Text paragraphs with inline content and alignment. |
| `HeadingBlock` | Headings (H1–H6) with inline content. |
| `TableBlock` | Tables: rows, columns, header row detection. |
| `ListBlock` | Bullet / numbered / lettered / roman lists with nested items. |
| `CodeBlockBlock` | Fenced code blocks with language tag. |
| `HorizontalRuleBlock` | Horizontal rules (`---`). |
| `ImageBlock` | Block-level images with alt text and source. |
| `LossMarkerBlock` | **Key design element** — marks content lost during parsing with severity (Info/Warning/Error). |

#### Inline Level (rich text within blocks)

| Type | Purpose |
|------|---------|
| `Inline` (abstract) | Base inline element. |
| `TextInline` | Plain text with optional `TextStyle` flags. |
| `BoldInline`, `ItalicInline`, `BoldItalicInline` | Emphasis inlines (nestable children). |
| `CodeInline` | Inline code spans. |
| `LinkInline` | Hyperlinks with URL and title. |
| `ImageInline` | Inline images. |
| `LineBreakInline`, `SoftBreakInline` | Line break variants. |

#### Supporting Types

| Type | Purpose |
|------|---------|
| `BlockType` (enum) | Discriminator for block pattern matching. |
| `InlineType` (enum) | Discriminator for inline pattern matching. |
| `TextStyle` (flags enum) | Normal, Bold, Italic, Underline, Strikethrough, Superscript, Subscript, Monospace. |
| `TextAlignment` (enum) | Left, Center, Right, Justify. |
| `ListStyle` (enum) | Bullet, Numbered, LetteredLower/Upper, RomanLower/Upper. |
| `LossSeverity` (enum) | Info, Warning, Error. |
| `Rectangle` (struct) | Geometry with intersection/containment checks. |
| `Point` (struct) | 2D point. |

#### Design Patterns in Core

- **Sealed classes with `required`/`init`-only properties** — immutable domain objects.
- **Abstract base + sealed subclasses** — type hierarchy for `Block`, `Inline`, `DocumentPage`.
- **Enum-based discriminators** — `BlockType`, `InlineType` for pattern matching.
- **Flags enum** — combinatorial `TextStyle`.
- **Value types (structs)** — geometry primitives (`Rectangle`, `Point`).

---

### `Pdf/` — PDF Parser (planned)

Will implement per **ISO 32000-1/-2**. Scope (from constitution):

- Text-layer PDFs including modern formats (xref streams, object streams, ToUnicode CMap).
- Scanned PDFs are **out of scope** (no text layer → no markdown without OCR).

Expected internal structure:

```
Pdf/
├── Tokenizer/         # PDF token/lexical analysis
├── CrossReference/    # xref table and xref stream parsing
├── ObjectParser/      # PDF object model (dictionaries, streams, arrays, etc.)
├── TextDecoder/       # CMap, ToUnicode, font encoding
├── PageParser/        # Content stream parsing (operators → blocks/inlines)
└── PdfParser.cs       # Public entry point → produces ParsedDocument
```

---

### `Excel/Xlsx/` — XLSX Parser (planned)

Will implement per **ECMA-376 (OpenXML)**. XLSX files are ZIP archives containing XML.

Expected internal structure:

```
Excel/Xlsx/
├── PackageReader/     # ZIP extraction (BCL ZipArchive allowed)
├── SharedStrings/     # Shared string table parsing
├── StylesReader/      # Cell styles, number formats
├── SheetReader/       # Worksheet XML → cells → blocks/inlines
└── XlsxParser.cs      # Public entry point → produces ParsedDocument
```

---

### `Excel/Xls/` — XLS Parser (planned)

Will implement per **BIFF8** format specification. Binary format, no ZIP/XML.

Expected internal structure:

```
Excel/Xls/
├── BiffReader/        # Binary record reader (BOF, EOF, etc.)
├── RecordParsers/     # Format-specific record decoders
├── SheetParser/       # Worksheet structure → cells → blocks/inlines
└── XlsParser.cs       # Public entry point → produces ParsedDocument
```

---

### `Markdown/` — Markdown Writer (planned)

Consumes `ParsedDocument` and produces **CommonMark-compliant** markdown.

Expected internal structure:

```
Markdown/
├── InlineWriter.cs    # TextInline, BoldInline, LinkInline → markdown text
├── BlockWriter.cs     # Paragraph, Heading, Table, List → markdown blocks
├── TableWriter.cs     # Pipe table formatting with alignment
├── ListWriter.cs      # Bullet/numbered/lettered list formatting
└── MarkdownWriter.cs  # Public entry point: ParsedDocument → string/Stream
```

---

### `Tests/` — Test Suite

```
Tests/
├── Fixtures/          # Real minimal files + expected .md output
│   ├── pdf/
│   ├── xlsx/
│   └── xls/
└── (test classes)     # Tests pinning exact expected markdown per fixture
```

Per the constitution: **nothing ships without a fixture** — a real minimal reproduction file plus a test that pins the exact expected markdown output.

---

## Data Flow

```
┌─────────────────────────────────────────────────────────────────────┐
│                        INPUT LAYER                                  │
│                                                                     │
│   File Path / Stream                                                │
│   ├── .pdf   ──────┐                                               │
│   ├── .xlsx  ──────┤                                               │
│   └── .xls   ──────┤                                               │
└─────────────────────┼───────────────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────────────┐
│                       PARSER LAYER                                  │
│                                                                     │
│   ┌──────────┐   ┌───────────┐   ┌──────────┐                     │
│   │  Pdf/    │   │ Excel/Xlsx│   │ Excel/Xls│                     │
│   │  Parser  │   │  Parser   │   │  Parser  │                     │
│   └────┬─────┘   └─────┬─────┘   └────┬─────┘                     │
│        │               │              │                             │
│        │  Format-specific parsing     │                             │
│        │  (binary/ZIP/text streams)   │                             │
│        │               │              │                             │
└────────┼───────────────┼──────────────┼────────────────────────────┘
         │               │              │
         └───────────────┼──────────────┘
                         │
                         ▼
              ┌─────────────────────┐
              │  Core/              │
              │  ParsedDocument     │  ◄── Universal Intermediate Representation
              │                     │
              │  ├── Title          │
              │  ├── Metadata       │
              │  └── Pages[]        │
              │       ├── Blocks[]  │
              │       │    └── Inlines[]
              │       └── Dimensions│
              └──────────┬──────────┘
                         │
                         ▼
              ┌─────────────────────┐
              │  Markdown/          │
              │  Writer             │  ◄── CommonMark output
              └──────────┬──────────┘
                         │
                         ▼
              ┌─────────────────────┐
              │  OUTPUT             │
              │  .md file / string  │
              └─────────────────────┘
```

### Detailed Data Flow Steps

1. **File Ingestion** — Caller provides a file path or stream. Format is determined by extension or sniffing.

2. **Format-Specific Parsing** — The appropriate parser reads the binary format per its specification:
   - **PDF**: Tokenize → resolve xref → parse objects → decode text (CMap/ToUnicode) → extract content streams → emit blocks/inlines.
   - **XLSX**: Unzip → parse shared strings + styles + worksheet XML → map cells to blocks/inlines.
   - **XLS**: Read BIFF8 binary records → decode cell values + formatting → map to blocks/inlines.

3. **IR Population** — Parsers produce a `ParsedDocument` using the Core domain model. Each page contains blocks, each block contains inlines. Unsupported features produce `LossMarkerBlock` entries.

4. **Markdown Rendering** — The writer traverses `ParsedDocument` and emits valid CommonMark:
   - `HeadingBlock` → `# Heading`
   - `TableBlock` → pipe table with alignment row
   - `ListBlock` → `- ` / `1. ` / `a. ` etc.
   - `CodeBlockBlock` → fenced code blocks with language tag
   - `LossMarkerBlock` → `> ⚠ ...` visible loss note

5. **Output** — Deterministic markdown string or stream. Same input always produces same output.

---

## Key Architectural Decisions

| # | Decision | Rationale |
|---|----------|-----------|
| 1 | BCL allowed for ZIP/encodings only | Infrastructure, not document semantics. DEFLATE must be hand-rolled. |
| 2 | Both .xlsx and .xls from day one | User requirement for legacy support. |
| 3 | Text-layer PDFs including modern formats | Covers Word/Chrome/LaTeX output. Scanned PDFs out of scope. |
| 4 | Full structure detection | LLM north star: preserve headings, tables, lists, code blocks, reading order. |
| 5 | Target `net10.0` | User chose latest framework. |

Full decisions register: `spec/constitution.md` §6.

---

## Design Principles

1. **Radical from-scratch** — No third-party PDF or Excel libraries. Every parser built per published ISO/ECMA specs.
2. **No AI slop** — Every public API has documented intent. No speculative abstraction, no magic constants, no dead code.
3. **Correct parsing, honest degradation** — Parse to spec, not happy path. Unsupported features produce visible `LossMarkerBlock` entries, never silent data loss.
4. **LLM-friendliness as north star** — Output markdown lets an LLM recover source document semantics, structure, and reading order.
5. **Fixture-driven development** — Nothing ships without a real minimal reproduction file and a test pinning exact expected output.

---

## Build & Test

```bash
# Build
dotnet build Parsh/Parsh.csproj

# Run tests (when tests exist)
dotnet test Parsh/Tests/
```

---

## Current State

| Module | Status |
|--------|--------|
| `Core/` | Defined — `DocumentModel.cs` (313 lines) |
| `Pdf/` | Empty placeholder |
| `Excel/Xlsx/` | Empty placeholder |
| `Excel/Xls/` | Empty placeholder |
| `Markdown/` | Empty placeholder |
| `Tests/` | Empty — no fixtures or tests yet |

Next step per the constitution: define the output contract (exact markdown shape rules), then build the fixture corpus, then implement parsers bottom-up.
