# Class diagram: DwarfLink.Runtime

The generated code for .NET (C#, VB.NET, F#) calls this library
(`PLAN.md`, section 7). It depends neither on ElfTools.NET nor on the other
projects of DwarfLink. `ClassDiagramTests` checks that the diagram shows every
public type and the inheritance between them.

```mermaid
classDiagram
    direction LR

    class IMemoryAccess {
        <<interface>>
        +Read(ulong address, Span~byte~ destination)
        +Write(ulong address, ReadOnlySpan~byte~ source)
    }
    class MemoryImage {
        +FromElf(string path)$ MemoryImage
        +Map(ulong address, ulong size)
    }
    class TargetMemory {
        +IMemoryAccess Access
        +bool IsLittleEndian
        +int AddressSize
        +bool IsConstWritable
        +bool IsReadOnly
        +AsReadOnly() TargetMemory
        +AsWritable() TargetMemory
        +ReadBytes(address, count) byte[]
        +Read~T~(address) T
        +ReadArray~T~(address, count) T[]
        +ReadAddress(address) ulong
        +ReadBitField~T~(address, storageSize, leastSignificantBit, bitSize) T
        +ReadCString(address, maximumLength) string
        +Write...()
    }

    class IValueView~TValue~ {
        <<interface>>
        +Read() TValue
        +Write(TValue value)
    }
    class MemoryView {
        <<abstract>>
        +TargetMemory Memory
        +ulong Address
        +int Size
        +ReadRaw() byte[]
        +WriteRaw(byte[] bytes)
    }
    class StructView {
        <<abstract>>
    }
    class StructView_TValue["StructView&lt;TValue&gt;"] {
        <<abstract>>
        #ReadMembers(TargetMemory block) TValue
        #WriteMembers(TargetMemory block, TValue value)
    }
    class ValueArrayView~T~ {
        +int Length
        +this[int index] T
        +ReadAll() T[]
        +WriteAll(T[] values)
        +ReadCString() string
        +WithLength(int length) ValueArrayView~T~
    }
    class ArrayView_TView["ArrayView&lt;TView&gt;"] {
        +int Length
        +int ElementSize
        +this[int index] TView
        +WithLength(int length) ArrayView
    }
    class ArrayView_TView_TValue["ArrayView&lt;TView, TValue&gt;"] {
        +ReadAll() TValue[]
        +WriteAll(TValue[] values)
    }
    class PointerView {
        +ulong TargetAddress
    }
    class PointerView_TView["PointerView&lt;TView&gt;"] {
        +this[long index] TView
        +Dereference() TView
        +AsArray(int length) ArrayView
    }
    class ValuePointerView~T~ {
        +this[long index] T
        +Dereference() T
        +AsArray(int length) ValueArrayView~T~
        +ReadCString(int maximumLength) string
    }
    class OpaqueView {
        +Read() byte[]
        +Write(byte[] value)
    }
    class VariableGroup {
        <<abstract>>
        +TargetMemory Memory
    }
    class RawSnapshot {
        <<abstract>>
        #TargetMemory Memory
        +GetBytes() byte[]
    }
    class SnapshotArray {
        +Create~T~(int length, Func~T~ createElement)$ T[]
    }
    class SymbolInfo {
        +string Path
        +ulong Address
        +int Size
        +string TypeName
        +int LeastSignificantBit
        +int BitSize
    }
    class SymbolCollection {
        +this[string path] SymbolInfo
        +TryGetSymbol(string path, out SymbolInfo symbol) bool
    }

    MemoryView <|-- StructView
    MemoryView <|-- ValueArrayView
    MemoryView <|-- ArrayView_TView
    MemoryView <|-- PointerView
    MemoryView <|-- OpaqueView
    StructView <|-- StructView_TValue
    ArrayView_TView <|-- ArrayView_TView_TValue
    PointerView <|-- PointerView_TView
    PointerView <|-- ValuePointerView

    IMemoryAccess <|.. MemoryImage
    IValueView <|.. StructView_TValue
    IValueView <|.. ValueArrayView
    IValueView <|.. ArrayView_TView_TValue
    IValueView <|.. PointerView
    IValueView <|.. OpaqueView
    TargetMemory --> IMemoryAccess
    MemoryView --> TargetMemory
    VariableGroup --> TargetMemory
    RawSnapshot --> TargetMemory
    SymbolCollection *-- SymbolInfo
```

## Which view belongs to which C type

| C type | View |
|---|---|
| Number, `bool`, `char`, enum, bit field | none: a property that calls `Read`/`Write` or `ReadBitField`/`WriteBitField` |
| `struct`, `union` | generated class based on `StructView<TValue>`, or on `StructView` without snapshots |
| `uint16_t samples[8]` | `ValueArrayView<ushort>` |
| `float grid[3][4]` | `ArrayView<ValueArrayView<float>, float[]>` |
| `struct Motor motors[2]` | `ArrayView<MotorView, MotorValue>`, or `ArrayView<MotorView>` without snapshots |
| `float *` | `ValuePointerView<float>` |
| `struct Motor *` | `PointerView<MotorView>` |
| `void *`, function pointer | `PointerView` |
| types that .NET does not have, for example `long double` | `OpaqueView` |

The generated snapshot of a struct is a class with one property per member; that
of a union, or of a struct with an unnamed union, is based on `RawSnapshot`. The
root class and the classes of units and functions are based on `VariableGroup`.

## Rules

- A view holds no data. Every access is a transfer, and `ReadAll`, `WriteAll`
  and the `Read` and `Write` of a snapshot are one transfer for the whole data.
  A bit field is written with two transfers (read, modify, write).
- `Address` is always the place of the data itself. The address that a pointer
  holds is `TargetAddress`.
- `const` data gets its views from `TargetMemory.AsReadOnly()`; each write then
  throws a `NotSupportedException`. A pointer in `const` data can still lead to
  data that is writable.
- `isConstWritable: true` in the constructor of `TargetMemory` lifts this for all
  `const` data; `AsReadOnly()` then returns the writable memory. Setters for
  `const` scalars exist only in code generated with the profile switch
  `writableConst`, which also sets this option. The write can still fail or have
  no effect: the data may be in flash, or the compiler may have put the old value
  into the code.
- A value that does not fit into a bit field is refused, not cut off.
- A flexible array (`uint16_t data[]`) has the length 0 until
  `WithLength(length)` gives it the real one.
