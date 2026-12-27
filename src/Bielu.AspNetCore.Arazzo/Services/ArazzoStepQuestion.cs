using System.Text.Json.Nodes;
using Bielu.Arazzo.Models;

namespace Bielu.AspNetCore.Arazzo.Services;

/// <summary>What a step asks the reader during a run, written as its <c>x-ask</c> extension.</summary>
internal sealed class ArazzoStepQuestion(string message, IReadOnlyList<string> inputs)
{
    /// <summary>The extension <c>@bielu/scalar-arazzo-runner</c> reads.</summary>
    public const string ExtensionName = "x-ask";

    public JsonObject ToExtension() => new()
    {
        ["message"] = message,
        ["inputs"] = new JsonArray([.. inputs.Select(input => JsonValue.Create(input))]),
    };

    /// <summary>
    /// Fails on an input the workflow doesn't have, or an answer its schema doesn't allow, which would otherwise
    /// only show up in a run, and only once it gets to the step.
    /// </summary>
    public static void Validate(
        string workflowId, string stepId, ArazzoStepQuestion? question, IReadOnlyList<(string Input, JsonValue Answer)> answers, JsonNode? schema)
    {
        var step = $"Step '{stepId}' of workflow '{workflowId}'";
        if (answers.FirstOrDefault(answer => question?.Asks(answer.Input) != true) is { Input: { } notAsked })
        {
            throw new InvalidOperationException($"{step} goes on by the answer to '{notAsked}', which it doesn't ask for; add it to Ask(...).");
        }

        // A $ref points into the document's components, which the workflow doesn't know.
        if (question is null || schema?["$ref"] is not null)
        {
            return;
        }

        var properties = schema?["properties"] as JsonObject;
        if (question.FirstUnknown(properties) is { } unknown)
        {
            var known = properties is { Count: > 0 } ? $"it has {string.Join(", ", properties.Select(property => $"'{property.Key}'"))}" : "it has none";
            throw new InvalidOperationException($"{step} asks for '{unknown}', which is not an input of the workflow; {known}. Names are case-sensitive.");
        }

        foreach (var (input, answer) in answers)
        {
            if (properties![input]?["enum"] is JsonArray allowed && !allowed.Any(value => JsonNode.DeepEquals(value, answer)))
            {
                throw new InvalidOperationException(
                    $"{step} goes on by the answer {answer.ToJsonString()} to '{input}', which can only be {string.Join(", ", allowed.Select(value => value?.ToJsonString() ?? "null"))}.");
            }
        }
    }

    private bool Asks(string input) => inputs.Contains(input, StringComparer.Ordinal);

    private string? FirstUnknown(JsonObject? properties) => inputs.FirstOrDefault(input => properties?.ContainsKey(input) != true);

    // What ends a Runtime Expression in a condition, which has no way to quote a name.
    private static bool EndsExpression(char character) => char.IsWhiteSpace(character) || "{}()[]'\"`,;=<>!&|#".Contains(character);

    /// <summary>A success action that goes to a step when the reader gave an answer.</summary>
    public static ArazzoSuccessAction GoTo(string input, JsonValue answer, string stepId)
    {
        if (input.Any(EndsExpression))
        {
            throw new ArgumentException(
                $"A condition can't read the input '{input}', because of the characters in its name; give it a name such as '{string.Concat(input.Where(character => !EndsExpression(character)))}'.",
                nameof(input));
        }

        var text = answer.TryGetValue<string>(out var value) ? value : answer.ToJsonString();
        return new ArazzoSuccessAction
        {
            Name = $"{input}-{text}",
            Type = ArazzoSuccessActionType.Goto,
            StepId = stepId,
            // In a condition, a text is quoted with ' and a ' in it doubled.
            Criteria = [new ArazzoCriterion { Condition = $"$inputs.{input} == {(value is null ? text : $"'{value.Replace("'", "''")}'")}" }],
        };
    }
}
