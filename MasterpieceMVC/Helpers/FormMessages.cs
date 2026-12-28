using System.Text.RegularExpressions;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace MasterpieceMVC.Helpers;

/// <summary>What a person reads when a form field has no usable value. The standard sentences ("The value '' is invalid.") help nobody.</summary>
public sealed partial class FormMessages : IValidationMetadataProvider
{
    /// <summary>A rule without its own sentence gets one that says what to do ("The field Capacity must be between 1 and 32767." does not).</summary>
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var name = Name(context.Key.Name);
        foreach (var rule in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>()
                     .Where(rule => rule.ErrorMessage is null && rule.ErrorMessageResourceName is null))
        {
            var sentence = rule switch
            {
                RequiredAttribute => $"{name} is missing.",
                EmailAddressAttribute => "Enter a valid email address.",
                StringLengthAttribute { MinimumLength: > 0 } => $"{name} needs {{2}} to {{1}} characters.",
                StringLengthAttribute => $"{name} can have at most {{1}} characters.",
                RangeAttribute range when IsOpenEnded(range.Maximum) => $"{name} must be {{1}} or more.",
                RangeAttribute => $"{name} must be from {{1}} to {{2}}.",
                RegularExpressionAttribute => $"Choose a valid {name.ToLowerInvariant()}.",
                _ => null
            };
            // Setting even an empty message would remove the standard one, so rules of other kinds stay untouched.
            if (sentence is not null) rule.ErrorMessage = sentence;
        }
    }

    // The largest value a column can hold is no limit a person should read about.
    private static bool IsOpenEnded(object maximum) =>
        decimal.TryParse(Convert.ToString(maximum, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, out var value) && value >= short.MaxValue;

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
