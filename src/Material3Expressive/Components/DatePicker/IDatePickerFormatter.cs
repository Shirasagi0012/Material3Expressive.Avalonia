using System.Globalization;

namespace Material3Expressive.Components;

/// <summary>Formats calendar headings and date descriptions without changing numeric input parsing.</summary>
/// <remarks>Corresponds to the fixed Material3 DatePickerFormatter. Dates have no time zone;
/// they represent the same calendar day as the upstream UTC-midnight value. Replace the formatter
/// property when its configuration changes. An empty string is displayed as supplied.</remarks>
public interface IDatePickerFormatter
{
    /// <summary>Formats the month and year for month navigation and range calendar headings.</summary>
    /// <returns>The heading text. The picker displays a hyphen for a null result.</returns>
    string? FormatMonthYear(DateOnly? month, CultureInfo culture);

    /// <summary>Formats a selected date, a range endpoint, or a date referenced in a validation error.</summary>
    /// <param name="date">The calendar date, or null for an empty selection.</param>
    /// <param name="culture">The culture used by the picker.</param>
    /// <param name="forContentDescription">True for the accessible date description. False for visible text.</param>
    /// <returns>The date text. A null result selects the headline's placeholder, leaves a day button's
    /// description empty, or inserts the literal "null" into a disallowed-date error.</returns>
    string? FormatDate(DateOnly? date, CultureInfo culture, bool forContentDescription = false);
}
