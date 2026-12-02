# OOs.Common.Generators

`OOs.Common.Generators` is a Roslyn incremental source-generator package used by the
OOs.Common libraries. It is delivered as an analyzer and contains shared compile-time
code-generation functionality.

## Product information generation

The `ProductInfoGenerator` "mirrors" assembly metadata attributes into compile-time
constants. This helps to avoid accessing common product metadata via reflection for performance reasons and satisfies general AOT scenario requirements, e.g.

Apply the generated `GenerateProductInfo` attribute to the assembly:

```csharp
[assembly: OOs.Generators.GenerateProductInfo]
[assembly: AssemblyCompany("Lapiniot")]
[assembly: AssemblyCopyright("Copyright")]
[assembly: AssemblyDescription("Shared utility libraries")]
[assembly: AssemblyFileVersion("1.2.3.4")]
[assembly: AssemblyInformationalVersion("1.2.3")]
[assembly: AssemblyProduct("OOs.Common")]
[assembly: AssemblyTitle("OOs.Common")]
[assembly: AssemblyVersion("1.2.3.0")]
[assembly: AssemblyTrademark("Lapiniot")]
```

The generator also emits a global using for `OOs.Generators`, so the attribute can
usually be written as:

```csharp
[assembly: GenerateProductInfo]
```

The generated `ProductInfo` class is internal to the consuming assembly and contains
only values found among the assembly attributes:

```csharp
internal static class ProductInfo
{
    public const string Company = "Lapiniot";
    public const string Copyright = "Copyright";
    public const string Description = "Shared utility libraries";
    public const string FileVersion = "1.2.3.4";
    public const string InformationalVersion = "1.2.3";
    public const string Product = "OOs.Common";
    public const string Title = "OOs.Common";
    public const string Version = "1.2.3.0";
    public const string Trademark = "Lapiniot";
}
```

Supported assembly metadata mappings:

| Assembly attribute | Generated constant |
|---|---|
| `AssemblyCompanyAttribute` | `Company` |
| `AssemblyCopyrightAttribute` | `Copyright` |
| `AssemblyDescriptionAttribute` | `Description` |
| `AssemblyFileVersionAttribute` | `FileVersion` |
| `AssemblyInformationalVersionAttribute` | `InformationalVersion` |
| `AssemblyProductAttribute` | `Product` |
| `AssemblyTitleAttribute` | `Title` |
| `AssemblyVersionAttribute` | `Version` |
| `AssemblyTrademarkAttribute` | `Trademark` |

## Consumption

This package is consumed as a Roslyn analyzer. It does not add runtime types to the
application, and the embedded `GenerateProductInfo` attribute requires no separate
runtime reference.