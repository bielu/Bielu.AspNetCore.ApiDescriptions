using System.ComponentModel;
using Bielu.AspNetCore.OpenRpc.Attributes;
using Microsoft.AspNetCore.Http;
using StreamJsonRpc;

namespace JsonRpcCalculator;

/// <summary>The JSON-RPC target each WebSocket connection to <c>/rpc</c> exposes.</summary>
[Tags("calculator")]
public sealed class Calculator
{
    /// <summary>The error code <see cref="Divide"/> returns for a division by zero.</summary>
    public const int DivisionByZero = 1;

    [EndpointSummary("Adds two numbers.")]
    public double Add(double a, double b) => a + b;

    [EndpointSummary("Subtracts b from a.")]
    public double Subtract(double a, double b) => a - b;

    [EndpointSummary("Divides a by b.")]
    [OpenRpcError(DivisionByZero, "Division by zero.")]
    public double Divide(double a, double b) =>
        b == 0 ? throw new LocalRpcException("Division by zero.") { ErrorCode = DivisionByZero } : a / b;

    [EndpointSummary("Summarizes a list of numbers.")]
    [EndpointDescription("Takes its params by name, as the properties of a single request object.")]
    [JsonRpcMethod(UseSingleObjectParameterDeserialization = true)]
    public Statistics Summarize(StatisticsRequest request)
    {
        var values = request.Values;
        if (values.Count == 0)
        {
            return new Statistics(0, null, null, null);
        }

        var mean = Math.Round(values.Average(), request.Decimals);
        return new Statistics(values.Count, values.Min(), values.Max(), mean);
    }

    [JsonRpcMethod("calc.version")]
    [Description("The version of the calculator.")]
    public string Version() => "1.0.0";

    [JsonRpcIgnore]
    public void Reset()
    {
    }
}

/// <summary>The params of <see cref="Calculator.Summarize"/>.</summary>
public sealed record StatisticsRequest
{
    /// <summary>The numbers to summarize.</summary>
    public required List<double> Values { get; init; }

    /// <summary>The number of decimals the mean is rounded to.</summary>
    public int Decimals { get; init; } = 2;
}

/// <summary>A summary of a list of numbers.</summary>
public sealed record Statistics(int Count, double? Min, double? Max, double? Mean);
