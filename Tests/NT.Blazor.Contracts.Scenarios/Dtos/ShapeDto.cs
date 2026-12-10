using System.Text.Json.Serialization;

namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     An abstract polymorphic body and result, told apart by "$type".
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(CircleDto), "circle")]
[JsonDerivedType(typeof(SquareDto), "square")]
public abstract record ShapeDto(string Label);