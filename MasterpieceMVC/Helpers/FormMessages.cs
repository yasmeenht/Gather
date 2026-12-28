using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace MasterpieceMVC.Helpers;

/// <summary>What a person reads when a form field has no usable value. The standard sentences ("The value '' is invalid.") help nobody.</summary>
public static partial class FormMessages
{
    public static void Use(DefaultModelBindingMessageProvider messages)
    {
        messages.SetValueMustNotBeNullAccessor(value => string.IsNullOrEmpty(value) ? "Fill in every required field." : $"“{Short(value)}” does not work here.");
        messages.SetAttemptedValueIsInvalidAccessor((value, name) => string.IsNullOrWhiteSpace(value) ? $"{Name(name)} is missing." : $"“{Short(value)}” does not work for {Name(name).ToLowerInvariant()}.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(Any);
        messages.SetValueIsInvalidAccessor(Any);
        messages.SetUnknownValueIsInvalidAccessor(name => $"Check {Name(name).ToLowerInvariant()}.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Check the fields of this form.");
        messages.SetValueMustBeANumberAccessor(name => $"{Name(name)} must be a number.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "Enter a number.");
    }

    private static string Any(string value) => string.IsNullOrWhiteSpace(value) ? "A value is missing." : $"“{Short(value)}” does not work here.";
    private static string Short(string value) => value.Length > 40 ? value[..40] + "…" : value;

    /// <summary>"UnitPrice" becomes "Unit price".</summary>
    private static string Name(string? field)
    {
        var words = Capitals().Replace((field ?? "").Split('.')[^1], " ").ToLowerInvariant();
        return words.Length == 0 ? "This field" : char.ToUpperInvariant(words[0]) + words[1..];
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex Capitals();
}
