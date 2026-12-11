---
title: Dependency injection and telemetry
description: Register the PdfNetStack optimizer in ASP.NET Core and other .NET hosts, bind its options from appsettings.json, and trace its runs with OpenTelemetry.
since: '1.4'
sidebar:
  label: Dependency injection
faq:
  - q: How do I use PdfNetStack with ASP.NET Core dependency injection?
    a: Add the PdfNetStack.Extensions.Hosting package and call services.AddPdfNetStack, with a configuration section or in code. It registers IPdfOptimizer as a singleton, and the options and limits it reads.
  - q: Does PdfNetStack support OpenTelemetry?
    a: Yes, from version 1.4. Each run of IPdfOptimizer is an activity and records duration, input and output size and a run counter, under the source and meter name in PdfNetStackTelemetry.Name.
---

PdfNetStack.Extensions.Hosting registers the optimizer as a service in ASP.NET Core, worker
services and any .NET host, binds its options from configuration, and reports each run to
OpenTelemetry.

## Short answer

Add the package, call `AddPdfNetStack` with the `PdfNetStack` configuration section, and take
`IPdfOptimizer` where you need it.

```bash
dotnet add package PdfNetStack.Extensions.Hosting
```

```csharp sample="hosting.cs" region="register"
```

```csharp sample="hosting.cs" region="endpoint"
```

`IPdfOptimizer.OptimizeAsync` runs `PdfOptimizer.OptimizeAsync` with the configured options: it
never changes its input, and writes the input unchanged when no verified saving exists. An
overload takes `PdfOptimizerOptions` for one run, limits included. The package needs .NET 8 or
later.

## Configuration

```json
{
  "PdfNetStack": {
    "Optimizer": { "Preset": "Balanced", "Linearize": true },
    "Limits": { "MaxInputBytes": 104857600, "Timeout": "00:00:30" }
  }
}
```

- Keys under `Optimizer` are the properties of `PdfOptimizerOptions`, and keys under `Limits` those
  of `PdfLimits`, matched without regard to case.
- `Preset` (`Default`, `Balanced` or `Smallest`) is the starting point the other keys change,
  wherever it comes in the section.
- An empty value or `null` clears an option that can be null, such as `JpegQuality`.
- `Timeout` takes a duration such as `00:00:30`, or `Infinite`.
- A key that names no option, or a value that does not parse, throws `InvalidOperationException`
  with the key's path when the options are first read, so a typo does not pass unnoticed.
- Each key is read explicitly, without reflection, so the binding is safe under trimming and
  Native AOT.

Options can be set in code as well. The delegate runs after the configuration is bound, and
calling `AddPdfNetStack` again adds to the options without registering anything twice:

```csharp sample="hosting.cs" region="code"
```

## Resource limits

`PdfNetStackOptions.Limits` defaults to `PdfLimits.Untrusted` (256 MiB in, 60 seconds a call), not
to the library's `PdfLimits.Default`, since a host usually processes files it did not make. These
limits replace the optimizer's own `Limits` for every run, so set them under `PdfNetStack:Limits`.
A key under `PdfNetStack:Optimizer:Limits` throws `InvalidOperationException` when the options are
first read. See
[Resource limits](/concepts/resource-limits/).

The same limits are registered as `IOptions<PdfLimits>` for code that opens documents itself:

```csharp sample="hosting.cs" region="limits"
```

## What is registered

| Service | Lifetime | Holds |
|---|---|---|
| `IPdfOptimizer` | Singleton | Optimizes with the options current at the start of each run |
| `IOptions<PdfNetStackOptions>` | Singleton | `Optimizer` and `Limits`, as bound and configured |
| `IOptions<PdfOptimizerOptions>` | Singleton | `Optimizer` with its `Limits` replaced by the host's |
| `IOptions<PdfLimits>` | Singleton | The host's `Limits` |

`IPdfOptimizer` reads the options afresh for every run, so a reloaded configuration applies to the
next run. `IOptions<PdfOptimizerOptions>` and `IOptions<PdfLimits>` keep the values they were
first read with.

Every service registered here is thread safe. `PdfDocument` is not: open one per request or
operation, and never register one as a singleton.

## Telemetry

Each `IPdfOptimizer` run is an activity named `pdfnetstack.optimize`, and records four
instruments. The activity source and the meter are both named `PdfNetStackTelemetry.Name`,
`PdfNetStack`. With OpenTelemetry, subscribe to them with `AddSource(PdfNetStackTelemetry.Name)` in
`WithTracing` and `AddMeter(PdfNetStackTelemetry.Name)` in `WithMetrics`. The meter comes from the
host's `IMeterFactory` when there is one.

| Instrument | Kind | Unit |
|---|---|---|
| `pdfnetstack.optimize.duration` | Histogram | Seconds |
| `pdfnetstack.optimize.input.size` | Histogram | Bytes |
| `pdfnetstack.optimize.output.size` | Histogram | Bytes |
| `pdfnetstack.optimize.runs` | Counter | Runs |

Every measurement carries `pdfnetstack.optimize.disposition`: `Optimized`, `OriginalRetained`,
`UnsupportedRetained`, `LimitExceeded`, or `Failed` when the run threw, with `error.type` naming
the exception. Sizes are recorded for runs that complete. The activity carries the disposition,
`pdfnetstack.optimize.input.size`, `pdfnetstack.optimize.output.size` and
`pdfnetstack.optimize.pages`; a run that throws sets its status to error. Cancellation is measured
as a failed run too, and `error.type` tells it apart.

Any `MeterListener` sees the same instruments:

```csharp sample="hosting.cs" region="telemetry"
```

## Limits

- `IPdfOptimizer` is the only PdfNetStack service. Documents, forms, signing and text are used
  through the library as usual.
- .NET 8 and later. The library itself also runs on .NET Standard 2.0.

## Related

- [Compress PDF](/guides/compress-pdf/): what the optimizer does and the options it takes
- [Cancellation and progress](/guides/cancellation-and-progress/): pass the request's token
- [Resource limits](/concepts/resource-limits/): what `PdfLimits` bounds
- [Azure Functions](/guides/azure-functions/) and [AWS Lambda](/guides/aws-lambda/)
