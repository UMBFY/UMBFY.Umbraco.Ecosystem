# Schema Installation

## Option

```json
{
  "UMBFY": {
    "StarterKit": {
      "AutoInstallComponentSchema": false
    }
  }
}
```

Default is **off** for existing production sites. CleanHost validation enables it explicitly.

## Flow

1. Ensure Document Type folders  
2. Ensure Data Type folders  
3. Ensure reusable Data Types (native + UMBFY)  
4. Ensure shared item Element Types  
5. Ensure Block List Data Types  
6. Ensure component content/settings Element Types (additive property upgrade)  
7. Ensure Block Grid + demo Document Types  
8. Run `IStarterKitSchemaValidator`

## Result

`ComponentSchemaInstallationResult` reports `Created`, `Skipped`, `Diagnostics` (including `schema-version:starter-kit-component-schema-v4` and validation findings).
