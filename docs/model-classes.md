# Class diagram: DwarfLink.Model

The model has the facts of the debug information with the original C names
(`PLAN.md`, sections 2 and 6). `FirmwareModel.Load` reads it from an ELF file.
`ClassDiagramTests` checks that the diagram shows every public type and the
inheritance between them.

```mermaid
classDiagram
    direction LR

    class FirmwareModel {
        +bool IsLittleEndian
        +int AddressSize
        +IReadOnlyList~FirmwareUnit~ Units
        +IReadOnlyList~NamedType~ Types
        +IReadOnlyList~string~ RemovedVariables
        +Load(string path, ModelOptions? options)$ FirmwareModel
    }
    class ModelOptions {
        +bool IncludeStaticLocals
        +bool IncludeFunctions
    }
    class ModelException
    class FirmwareUnit {
        +SourceFile File
        +IReadOnlyList~Variable~ Variables
        +IReadOnlyList~FunctionScope~ Functions
        +IReadOnlyList~FirmwareFunction~ Subprograms
    }
    class FirmwareFunction {
        +string Name
        +string LinkageName
        +ulong Address
        +IReadOnlyList~FunctionParameter~ Parameters
        +ModelType ResultType
        +string ResultTypeName
        +CallObstacle Obstacle
        +CallLayout? Layout
        +bool IsExternal
        +SourceLocation? Location
    }
    class FunctionParameter {
        +string? Name
        +ModelType Type
        +string TypeName
    }
    class CallLayout {
        +IReadOnlyList~IReadOnlyList~FramePart~~ Arguments
        +FramePart? Result
        +bool ReturnsThroughMemory
        +int StackOffset
        +int StackSize
    }
    class FramePart {
        +int Offset
        +int Length
    }
    class CallObstacle {
        <<enumeration>>
    }
    class FunctionScope {
        +string Name
        +IReadOnlyList~Variable~ StaticLocals
    }
    class Variable {
        +string Name
        +ulong Address
        +ModelType Type
        +string TypeName
        +bool IsConst
        +bool IsExternal
        +SourceLocation? Location
    }
    class SourceFile {
        +string Path
        +string FullPath
    }
    class SourceLocation {
        +SourceFile File
        +int? Line
    }

    class ModelType {
        <<abstract>>
        +ulong? Size
    }
    class VoidType
    class FunctionType
    class BaseType {
        +string Name
        +BaseTypeEncoding Encoding
    }
    class BaseTypeEncoding {
        <<enumeration>>
    }
    class OpaqueType {
        +string Description
    }
    class ArrayType {
        +ModelType Element
        +IReadOnlyList~ulong~ Dimensions
    }
    class PointerType {
        +ModelType Target
        +bool IsTargetConst
    }
    class NamedType {
        <<abstract>>
        +string? Name
        +bool IsIncomplete
        +SourceLocation? Location
    }
    class EnumType {
        +bool IsSigned
        +IReadOnlyList~Enumerator~ Enumerators
    }
    class Enumerator {
        +string Name
        +Int128 Value
    }
    class CompositeType {
        <<abstract>>
        +IReadOnlyList~CompositeMember~ Members
    }
    class StructType
    class UnionType
    class CompositeMember {
        +string? Name
        +ModelType Type
        +string TypeName
        +bool IsConst
        +ulong Offset
        +BitField? BitField
        +SourceLocation? Location
    }
    class BitField {
        +int StorageSize
        +int LeastSignificantBit
        +int BitSize
    }

    ModelType <|-- VoidType
    ModelType <|-- FunctionType
    ModelType <|-- BaseType
    ModelType <|-- OpaqueType
    ModelType <|-- ArrayType
    ModelType <|-- PointerType
    ModelType <|-- NamedType
    NamedType <|-- EnumType
    NamedType <|-- CompositeType
    CompositeType <|-- StructType
    CompositeType <|-- UnionType

    FirmwareModel *-- FirmwareUnit
    FirmwareModel o-- NamedType
    FirmwareModel ..> ModelOptions
    FirmwareModel ..> ModelException
    FirmwareUnit *-- Variable
    FirmwareUnit *-- FunctionScope
    FirmwareUnit *-- FirmwareFunction
    FirmwareFunction *-- FunctionParameter
    FirmwareFunction --> ModelType : ResultType
    FirmwareFunction --> CallObstacle
    FirmwareFunction *-- CallLayout
    CallLayout *-- FramePart
    FirmwareFunction --> SourceLocation
    FunctionParameter --> ModelType
    FirmwareUnit --> SourceFile
    FunctionScope *-- Variable
    Variable --> ModelType
    Variable --> SourceLocation
    SourceLocation --> SourceFile
    NamedType --> SourceLocation
    BaseType --> BaseTypeEncoding
    ArrayType --> ModelType : Element
    PointerType --> ModelType : Target
    EnumType *-- Enumerator
    CompositeType *-- CompositeMember
    CompositeMember --> ModelType
    CompositeMember --> BitField
```

## How the model is built

`ModelBuilder` (internal) reads the units and their variables, `VariableLocation`
decodes the addresses, `RemovedVariableFilter` finds the variables that the
linker removed, `FunctionReader` reads the functions, `ArmCallingConvention` places their arguments, `TypeSpelling` writes types as in the C sources, `TypeBuilder` builds one type per type entry of the debug
information, and `SourceLocationReader` resolves the declaring files. Every unit
has its own copy of the types of a header; at the end `TypeMerger` merges equal
types, so that types can be compared by reference.
