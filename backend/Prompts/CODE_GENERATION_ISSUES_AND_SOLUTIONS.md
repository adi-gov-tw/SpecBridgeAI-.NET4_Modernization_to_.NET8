# Code Generation Issues and Solutions

This document records common issues encountered during .NET Framework to .NET 8/9 code conversion and their solutions. Use this as a reference to improve code generation quality.

---

## Table of Contents

1. [Duplicate Class Definition](#1-duplicate-class-definition)
2. [Missing Enum Definition](#2-missing-enum-definition)
3. [Duplicate Enum Definition in Different Namespaces](#3-duplicate-enum-definition-in-different-namespaces)
4. [Missing Properties in Shared Models](#4-missing-properties-in-shared-models)
5. [Nullable Reference Type Mismatch](#5-nullable-reference-type-mismatch)

---

## 1. Duplicate Class Definition

### Error Message
```
error CS0101: The namespace 'MyDashboardApp.Models' already contains a definition for 'LeaveRecord'
```

### Root Cause
The same class (e.g., `LeaveRecord`) was defined in multiple ViewModel files:
- `Models/LeaveFormViewModel.cs`
- `Models/FormQueryViewModel.cs`

Both files contained their own definition of `LeaveRecord` class.

### Solution
1. **Keep only ONE definition** of the shared class in ONE file
2. **Remove duplicate definitions** from other files
3. Use the shared class by referencing the same namespace

### Correct Pattern
```csharp
// FormQueryViewModel.cs - Contains the shared LeaveRecord class
namespace MyDashboardApp.Models
{
    public class FormQueryViewModel
    {
        public List<LeaveRecord> Results { get; set; } = new();
    }

    // Shared record model (used by FormQueryViewModel AND LeaveFormViewModel)
    public class LeaveRecord
    {
        public int Id { get; set; }
        public string EmployeeId { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime ApplyDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
```

```csharp
// LeaveFormViewModel.cs - Uses the shared LeaveRecord, does NOT redefine it
namespace MyDashboardApp.Models
{
    public class LeaveFormViewModel
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Category { get; set; }

        // Uses LeaveRecord from FormQueryViewModel.cs (same namespace)
        public List<LeaveRecord> Results { get; set; } = new();
    }
    // NO LeaveRecord class definition here!
}
```

### Prevention Rules for LLM
- Before defining a new class, check if a similar class already exists in the project
- If multiple ViewModels need the same result type, define it ONCE and share
- Consider creating a separate `Models/SharedModels.cs` for commonly used types

---

## 2. Missing Enum Definition

### Error Message
```
error CS0246: The type or namespace name 'OvertimeStatus' could not be found (are you missing a using directive or an assembly reference?)
```

### Root Cause
The ViewModel used an enum type `OvertimeStatus` that was never defined anywhere.

```csharp
// OverTimeCancelFormViewModel.cs
public class OverTimeCancelFormViewModel
{
    public OvertimeStatus Status { get; set; }  // Error: OvertimeStatus not defined
}
```

### Solution
Define the enum in the same file or a shared location:

```csharp
namespace MyDashboardApp.Models
{
    /// <summary>
    /// Overtime status enumeration
    /// </summary>
    public enum OvertimeStatus
    {
        /// <summary>Pending approval</summary>
        Pending,
        /// <summary>Approved</summary>
        Approved,
        /// <summary>Rejected</summary>
        Rejected,
        /// <summary>Cancelled</summary>
        Cancelled
    }

    public class OverTimeCancelFormViewModel
    {
        public OvertimeStatus Status { get; set; }
        // ... other properties
    }
}
```

### Prevention Rules for LLM
- When using an enum type, ALWAYS define it in the same file or verify it exists
- Place enums at the beginning of the file, before class definitions
- Include XML documentation for each enum value

---

## 3. Duplicate Enum Definition in Different Namespaces

### Error Message
```
error CS0266: Cannot implicitly convert type 'MyDashboardApp.Services.OvertimeStatus' to 'MyDashboardApp.Models.OvertimeStatus'. An explicit conversion exists (are you missing a cast?)
```

### Root Cause
The same enum was defined in TWO different namespaces:
1. `MyDashboardApp.Models.OvertimeStatus` (in ViewModel file)
2. `MyDashboardApp.Services.OvertimeStatus` (in Service file)

```csharp
// In Models/OverTimeCancelFormViewModel.cs
namespace MyDashboardApp.Models
{
    public enum OvertimeStatus { Pending, Approved, Rejected, Cancelled }
}

// In Services/OverTimeCancelFormService.cs
namespace MyDashboardApp.Services
{
    public enum OvertimeStatus { Draft, Submitted, CancelRequested, Deleted }  // WRONG!
}
```

### Solution
1. **Keep ONLY ONE enum definition** in the Models namespace
2. **Remove the duplicate** from the Services namespace
3. **Use the Models enum** in Service files via `using MyDashboardApp.Models;`

### Correct Pattern
```csharp
// Services/OverTimeCancelFormService.cs
using MyDashboardApp.Models;  // Import the Models namespace

namespace MyDashboardApp.Services
{
    public class OverTimeCancelFormService : IOverTimeCancelFormService
    {
        private static readonly List<OverTimeCancelFormViewModel> _seedData = new()
        {
            new OverTimeCancelFormViewModel
            {
                Status = OvertimeStatus.Pending  // Uses Models.OvertimeStatus
            }
        };
    }
    // NO enum definition here!
}
```

### Prevention Rules for LLM
- Enums should ONLY be defined in the `Models` namespace
- Services should NEVER define their own enums
- Always use `using` directive to import Models namespace in Services

---

## 4. Missing Properties in Shared Models

### Error Message
```
error CS0117: 'LeaveRecord' does not contain a definition for 'EmployeeName'
error CS1061: 'LeaveRecord' does not contain a definition for 'EmployeeName' and no accessible extension method...
```

### Root Cause
After consolidating duplicate classes, the remaining definition was missing properties that were present in the removed definition.

Original (removed):
```csharp
public class LeaveRecord
{
    public string EmployeeId { get; set; }
    public string EmployeeName { get; set; }  // Had this property
    public string Category { get; set; }
    // ...
}
```

Remaining (incomplete):
```csharp
public class LeaveRecord
{
    public DateTime ApplyDate { get; set; }
    public string Status { get; set; }
    // Missing EmployeeName!
}
```

### Solution
When consolidating duplicate classes, **merge ALL unique properties** from both definitions:

```csharp
public class LeaveRecord
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;  // Include this!
    public string Category { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime ApplyDate { get; set; }
    public string Status { get; set; } = string.Empty;
}
```

### Prevention Rules for LLM
- When defining shared models, include ALL properties needed by ALL consumers
- Check Views and Services to ensure all referenced properties exist
- Use comprehensive property definitions from the start

---

## 5. Nullable Reference Type Mismatch

### Warning Message
```
warning CS8766: Nullability of reference types in return type of 'OverTimeCancelFormViewModel? OverTimeCancelFormService.GetOvertimeDetail(int)' doesn't match implicitly implemented member 'OverTimeCancelFormViewModel IOverTimeCancelFormService.GetOvertimeDetail(int)' (possibly because of nullability attributes).
```

### Root Cause
The interface and implementation have different nullability annotations:

```csharp
// Interface - non-nullable return
public interface IOverTimeCancelFormService
{
    OverTimeCancelFormViewModel GetOvertimeDetail(int overtimeId);
}

// Implementation - nullable return (because FirstOrDefault can return null)
public class OverTimeCancelFormService : IOverTimeCancelFormService
{
    public OverTimeCancelFormViewModel? GetOvertimeDetail(int overtimeId)
    {
        return _seedData.FirstOrDefault(o => o.OvertimeId == overtimeId);
    }
}
```

### Solution
Make the interface return type nullable to match the implementation:

```csharp
public interface IOverTimeCancelFormService
{
    OverTimeCancelFormViewModel? GetOvertimeDetail(int overtimeId);  // Add ?
}
```

### Prevention Rules for LLM
- When using `FirstOrDefault()`, the return type should be nullable (`T?`)
- Interface and implementation must have matching nullability annotations
- Consider whether a method can logically return null and annotate accordingly

---

## Summary Checklist for Code Generation

Before generating code, the LLM should verify:

- [ ] **No duplicate class definitions** across multiple files
- [ ] **All used enums are defined** in the Models namespace
- [ ] **No duplicate enum definitions** in different namespaces
- [ ] **Shared models contain ALL required properties**
- [ ] **Nullable annotations match** between interfaces and implementations
- [ ] **Using directives** are correct (especially `using ProjectName.Models;`)

---

## File Organization Best Practices

```
Models/
├── SharedModels.cs          # Common types used across multiple ViewModels
│   ├── LeaveRecord
│   ├── OvertimeStatus (enum)
│   └── CommonEnums
├── FormQueryViewModel.cs    # Uses LeaveRecord from SharedModels
├── LeaveFormViewModel.cs    # Uses LeaveRecord from SharedModels
└── OverTimeCancelFormViewModel.cs

Services/
├── IFormQueryService.cs     # Uses Models.LeaveRecord
├── FormQueryService.cs      # Uses Models.LeaveRecord
└── ...
```

---

*Last Updated: 2025-11-27*
*Document Version: 1.0*
