using System.ComponentModel;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bielu.AspNetCore.OpenRpc.Tests.Fixtures;

public sealed record Pet(int Id, string Name, Pet? Parent, List<Pet> Children);

public sealed record Page<T>(List<T> Items, string? NextCursor);

/// <summary>A JSON-RPC target class covering every rule of the reflection-based method provider.</summary>
[Tags("math")]
[OpenRpcError(1, "Class-level failure.")]
[OpenRpcError(2, "Overridden by a method.")]
public sealed class Calculator : IDisposable
{
    public static int StaticHelper() => 0;

    public int Precision { get; set; }

    [EndpointSummary("Adds two numbers.")]
    [EndpointDescription("Returns a + b.")]
    [Tags("arithmetic")]
    public int Add(int a, int b) => a + b;

    [OpenRpcMethod("calc.divide")]
    [OpenRpcError(2, "Division by zero.")]
    [Description("Divides a by b.")]
    public Task<double> DivideAsync([Description("The dividend.")] double a, double b, CancellationToken cancellationToken) => Task.FromResult(a / b);

    public ValueTask<Pet> GetPetAsync(int id) => ValueTask.FromResult(new Pet(id, "fluffy", null, []));

    public Page<Pet> ListPets(string? filter, int limit, string? cursor = null, int? offset = null) => new([], null);

    public void Reset()
    {
    }

    public Task ResetAsync() => Task.CompletedTask;

    [OpenRpcMethod(IsNotification = true)]
    public void Log(string message)
    {
    }

    [Obsolete("Use Add.")]
    public int Plus(int a, int b) => a + b;

    [ExcludeFromDescription]
    public int Hidden() => 0;

    public T Echo<T>(T value) => value;

    public void Dispose()
    {
    }
}
