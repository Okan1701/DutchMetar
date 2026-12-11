## Plan: Decoded TAF Persistence Model

Implement a lean, normalized TAF domain model that captures key forecast elements per change group, while keeping the current ingestion pipeline intact. Evolve `Taf` into a richer root entity, add one child entity for forecast lines, and extend `RawTafFileParser` to populate both. Keep interfaces stable where possible, reuse existing `TafFileHandler` flow, and minimize cross-feature churn by only updating read models that currently expose TAF data.

### Scope (v1)
1. Decode and persist the base TAF report + all change/probability groups.
2. Keep raw TAF text intact for audit/debug parity.
3. Keep ingestion trigger flow unchanged (daily sync + notification).

### Detailed Data Model

#### 1) Update `Taf` root entity
File: [src/DutchMetar.Core/Domain/Entities/Taf.cs](src/DutchMetar.Core/Domain/Entities/Taf.cs)

Current fields stay:
- `Id` (from `Entity`)
- `AirportId`
- `Airport`
- `RawTaf`
- `Source`
- `SourceFileName`
- `IssuedAt` (keep nullable)

Add fields:
- `DateTimeOffset? ValidFrom` - decoded from main validity token (e.g., `1506/1612`).
- `DateTimeOffset? ValidTo` - decoded from main validity token.
- `bool IsAmended` - true when `TAF AMD`.
- `bool IsCorrected` - true when `TAF COR`.
- `ICollection<TafForecast> Forecasts` - child forecast lines.

Behavior rule:
- `IssuedAt` parse order: payload issue time -> `null` if it cannot be parsed.

#### 2) Add `TafForecast` child entity
File: [src/DutchMetar.Core/Domain/Entities/TafForecast.cs](src/DutchMetar.Core/Domain/Entities/TafForecast.cs)

Planned properties:
- `int TafId`
- `Taf? Taf`
- `bool IsHeaderSegment` - true for the base segment (general forecast for full TAF window).
- `TafForecastType ForecastType` - line change type (`None`, `Tempo`, `Becoming`, `From`).
- `int? ProbabilityPercent` - supports `PROB30`/`PROB40` (null when not probabilistic).
- `DateTimeOffset? ValidFrom`
- `DateTimeOffset? ValidTo`
- `bool IsCavok`
- `bool NoCloudsDetected`
- `int? WindDirection` (degrees)
- `int? WindSpeedKnots`
- `int? WindSpeedGustsKnots`
- `int? VisibilityMeters`
- `string? WeatherTokens` (store raw weather token group as-is, e.g., `-SHRA`, `TSRA BR`)
- `int Sequence` (segment order as appears in TAF)
- `ICollection<TafForecastCloudLayer> CloudLayers`

Notes:
- Keep `RawTaf` at the `Taf` root entity for traceability; do not store tokenized raw strings on `TafForecast`.
- Wind/visibility naming follows `Metar` for consistency.
- `PROB` is modeled as a modifier via `ProbabilityPercent`, so it can apply to `Tempo` (e.g., `PROB30 TEMPO`) or stand alone (`ForecastType = None`).

#### 3) Add `TafForecastType` enum
File: [src/DutchMetar.Core/Domain/Enums/TafForecastType.cs](src/DutchMetar.Core/Domain/Enums/TafForecastType.cs)

Values:
- `None = 0`
- `Tempo = 1`
- `Becoming = 2`
- `From = 3`

#### 4) Add `TafForecastCloudLayer` entity
File: [src/DutchMetar.Core/Domain/Entities/TafForecastCloudLayer.cs](src/DutchMetar.Core/Domain/Entities/TafForecastCloudLayer.cs)

Planned properties:
- `int TafForecastId`
- `TafForecast? TafForecast`
- `CeilingType Type` (reuse existing enum used by `MetarCeiling`)
- `int Height` (feet; use `-1` for unknown similar to `MetarXmlParser` behavior)
- `bool IsCumulonimbus`

#### 5) Weather token storage strategy (v1)
- Do not decode weather tokens into enums yet.
- Store raw tokens on `TafForecast.WeatherTokens` exactly as present in the forecast line.
- Keep parsing tolerant for multiple weather tokens in one line (`TSRA BR`, `-SHRA`).

### Planned Classes and Responsibilities

#### Parsing
1. `IRawTafFileParser` (update signature)
   - Add overload or replacement signature with fallback context:
   - `Taf ParseRawTafToEntity(string rawTaf, string? sourceFileName)`
2. `RawTafFileParser` (extend)
   - Keep payload extraction + base regex.
   - Add segment tokenization for header/BECMG/TEMPO/FM/PROB groups.
   - Build `Taf.Forecasts` in sequence order.
   - Populate `ProbabilityPercent` for probability segments.
   - Parse typed segment fields (`WindDirection`, `WindSpeedKnots`, `VisibilityMeters`, `IsCavok`, cloud layers).
   - Map weather token text as-is to `WeatherTokens` (no decoding).
   - Do not parse `IssuedAt` from filename; parse from payload only.

#### Processing
3. `TafFileHandler` (update usage only)
   - Call parser with filename context.
   - Keep airport reuse logic.
   - Persist `Taf` and child `TafForecast` in same save flow.
   - Keep current behavior of saving KNMI file even if parser fails.

#### Persistence / EF Core
4. `DutchMetarContext` (update)
   - Add `DbSet<TafForecast> TafForecasts`.
   - Add `DbSet<TafForecastCloudLayer> TafForecastCloudLayers`.
   - Configure one-to-many: `Taf -> Forecasts` with cascade delete.
   - Configure one-to-many: `TafForecast -> CloudLayers` with cascade delete.
   - Add useful indexes:
     - `Taf`: `(AirportId, IssuedAt)`
     - `TafForecast`: `(TafId, Sequence)`

#### Web read models (minimal impact)
5. `GetTafHistoryFeature` and result models
   - Keep existing payload contract by default.
   - Optional additive fields for root-level decoded data only (`ValidFrom`, `ValidTo`, `IsAmended`, `IsCorrected`) without exposing segment list yet.
6. `GetAirportSummariesFeature` / `AirportForecast`
   - Keep existing behavior; optionally expose validity window later.

### Implementation Steps
1. Add `TafForecastType` enum and `TafForecast` entity.
2. Add `TafForecastCloudLayer`.
3. Extend `Taf` entity with root decoded fields + navigation property.
4. Update `DutchMetarContext` mappings and add migration.
5. Update parser contract and implementation:
   - Parse header metadata (`AMD`, `COR`, issue time, validity).
   - Parse lines and classify `ForecastType`.
   - Populate `IsHeaderSegment`, `ForecastType`, `ProbabilityPercent`, `Sequence`.
   - Populate typed fields and cloud-layer child collection.
   - Store `WeatherTokens` as-is (no decoding).
   - Keep `IssuedAt` null when issue-time parsing fails.
6. Update `TafFileHandler` to pass source filename into parser.
7. Update tests:
   - parser unit tests for segment parsing/probability/header flag/fallback issue time,
   - parser unit tests for typed wind/visibility/cloud mapping,
   - parser unit tests for raw `WeatherTokens` extraction,
   - handler tests for persisted segment graph,
   - optional API tests if response fields are expanded.

### Migration Plan
1. Create EF migration for new columns on `Taf`.
2. Create new table `TafForecasts` with FK to `Tafs`.
3. Create `TafForecastCloudLayers` table with FK to `TafForecasts`.
4. Add indexes and optional check constraint.
5. No mandatory backfill in v1; historical rows keep empty segments until reprocessed.

### KISS + SOLID Guardrails
1. Single parser class remains the only TAF decoding entry point (SRP at file level with small private methods).
2. Do not introduce extra services unless parsing logic becomes clearly too large.
3. Keep DTO/API changes additive and minimal.
4. Use native typed fields in `TafForecast`; keep only `WeatherTokens` raw by design in v1.

### Draft Signatures

#### `Taf` (updated)
File: [src/DutchMetar.Core/Domain/Entities/Taf.cs](src/DutchMetar.Core/Domain/Entities/Taf.cs)

```csharp
using System.ComponentModel.DataAnnotations;
using DutchMetar.Core.Domain.Constants;

namespace DutchMetar.Core.Domain.Entities;

public class Taf : Entity
{
    public int AirportId { get; set; }

    public Airport? Airport { get; set; }

    public DateTimeOffset? IssuedAt { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsAmended { get; set; }

    public bool IsCorrected { get; set; }

    [MaxLength(int.MaxValue)]
    public required string RawTaf { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? Source { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? SourceFileName { get; set; }

    public ICollection<TafForecast> Forecasts { get; set; } = [];
}
```

#### `TafForecast`
File: [src/DutchMetar.Core/Domain/Entities/TafForecast.cs](src/DutchMetar.Core/Domain/Entities/TafForecast.cs)

```csharp
using System.ComponentModel.DataAnnotations;
using DutchMetar.Core.Domain.Constants;
using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Domain.Entities;

public class TafForecast : Entity
{
    public int TafId { get; set; }

    public Taf? Taf { get; set; }

    public int Sequence { get; set; }

    public bool IsHeaderSegment { get; set; }

    public TafForecastType ForecastType { get; set; }

    public int? ProbabilityPercent { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsCavok { get; set; }

    public bool NoCloudsDetected { get; set; }

    public int? WindDirection { get; set; }

    public int? WindSpeedKnots { get; set; }

    public int? WindSpeedGustsKnots { get; set; }

    public int? VisibilityMeters { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? WeatherTokens { get; set; }

    public ICollection<TafForecastCloudLayer> CloudLayers { get; set; } = [];
}
```

#### `TafForecastCloudLayer`
File: [src/DutchMetar.Core/Domain/Entities/TafForecastCloudLayer.cs](src/DutchMetar.Core/Domain/Entities/TafForecastCloudLayer.cs)

```csharp
using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Domain.Entities;

public class TafForecastCloudLayer : Entity
{
    public int TafForecastId { get; set; }

    public TafForecast? TafForecast { get; set; }

    public CeilingType Type { get; set; }

    public int Height { get; set; }

    public bool IsCumulonimbus { get; set; }
}
```

#### `TafForecastType`
File: [src/DutchMetar.Core/Domain/Enums/TafForecastType.cs](src/DutchMetar.Core/Domain/Enums/TafForecastType.cs)

```csharp
namespace DutchMetar.Core.Domain.Enums;

public enum TafForecastType
{
    None = 0,
    Tempo = 1,
    Becoming = 2,
    From = 3
}
```

#### `IRawTafFileParser` (updated contract)
File: [src/DutchMetar.Core/Features/DataWarehouse/Features/Taf/Parsers/IRawTafFileParser.cs](src/DutchMetar.Core/Features/DataWarehouse/Features/Taf/Parsers/IRawTafFileParser.cs)

```csharp
namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.Parsers;

public interface IRawTafFileParser
{
    Domain.Entities.Taf ParseRawTafToEntity(string rawTaf, string? sourceFileName);
}
```

#### `DutchMetarContext` additions
File: [src/DutchMetar.Core/Infrastructure/Data/DutchMetarContext.cs](src/DutchMetar.Core/Infrastructure/Data/DutchMetarContext.cs)

```csharp
public DbSet<TafForecast> TafForecasts { get; set; }

public DbSet<TafForecastCloudLayer> TafForecastCloudLayers { get; set; }

```

#### `DutchMetarContext` fluent mappings (planned)
File: [src/DutchMetar.Core/Infrastructure/Data/DutchMetarContext.cs](src/DutchMetar.Core/Infrastructure/Data/DutchMetarContext.cs)

```csharp
builder.Entity<Taf>()
    .HasMany(t => t.Forecasts)
    .WithOne(s => s.Taf)
    .HasForeignKey(s => s.TafId)
    .OnDelete(DeleteBehavior.Cascade);

builder.Entity<TafForecast>()
    .HasMany(s => s.CloudLayers)
    .WithOne(c => c.TafForecast)
    .HasForeignKey(c => c.TafForecastId)
    .OnDelete(DeleteBehavior.Cascade);

builder.Entity<Taf>()
    .HasIndex(t => new { t.AirportId, t.IssuedAt });

builder.Entity<TafForecast>()
    .HasIndex(s => new { s.TafId, s.Sequence });
```

### Further Considerations
1. Keep `WeatherTokens` raw for now, or normalize to enums in a later migration?
2. Should `ProbabilityPercent` be constrained to allowed values (`30`, `40`) at app level only, or also with a DB check constraint?
