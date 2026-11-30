// Run from the repository root with the JDK used by the desktop Compose reference:
// java scripts/ExportDesktopDates.java
import java.nio.file.Files;
import java.nio.file.Path;
import java.text.DateFormat;
import java.time.DayOfWeek;
import java.time.Month;
import java.time.chrono.IsoChronology;
import java.time.chrono.IsoEra;
import java.time.format.*;
import java.util.*;
import java.util.regex.Pattern;

class ExportDesktopDates {
    private static final Path DIRECTORY = Path.of("src/Material3Expressive/Components/DatePicker");
    private static final Pattern TOKENS = Pattern.compile("'(?:[^']|'')*'|([a-zA-Z])\\1*|.");

    public static void main(String[] args) throws Exception {
        export(FormatStyle.MEDIUM, "MediumDates.tsv");
        export(FormatStyle.FULL, "FullDates.tsv");
    }

    private static void export(FormatStyle style, String file) throws Exception {
        var rows = new TreeMap<String, TreeSet<String>>();
        for (var locale : DateFormat.getAvailableLocales()) {
            if (locale.hasExtensions()) continue;
            var row = describe(locale, style);
            rows.computeIfAbsent(row, key -> new TreeSet<>()).add(locale.toLanguageTag());
        }
        var output = new StringBuilder();
        for (var row : rows.entrySet()) {
            output.append(String.join(" ", row.getValue())).append('\t').append(row.getKey()).append('\n');
        }
        Files.writeString(DIRECTORY.resolve(file), output);
    }

    private static String describe(Locale locale, FormatStyle style) {
        var format = DateTimeFormatter.ofLocalizedDate(style).localizedBy(locale);
        var pattern = DateTimeFormatterBuilder.getLocalizedDateTimePattern(style, null, IsoChronology.INSTANCE, locale);
        var parts = TOKENS.matcher(pattern);
        var composite = new StringBuilder();
        TextStyle monthStyle = null, weekdayStyle = null;
        String era = "";
        while (parts.find()) {
            var part = parts.group();
            composite.append(switch (part) {
                case "y" -> "{0}";
                case "M" -> "{1}";
                case "MM" -> "{2}";
                case "d" -> "{3}";
                case "dd" -> "{4}";
                case "MMM", "MMMM" -> {
                    monthStyle = part.equals("MMM") ? TextStyle.SHORT : TextStyle.FULL;
                    yield "{5}";
                }
                case "EEE", "EEEE", "cccc" -> {
                    weekdayStyle = switch (part) {
                        case "EEE" -> TextStyle.SHORT;
                        case "EEEE" -> TextStyle.FULL;
                        default -> TextStyle.FULL_STANDALONE;
                    };
                    yield "{6}";
                }
                case "G" -> {
                    era = IsoEra.CE.getDisplayName(TextStyle.SHORT, locale);
                    yield "{7}";
                }
                default -> {
                    if (parts.group(1) != null) throw new IllegalArgumentException(pattern);
                    if (part.equals("''")) yield "'";
                    yield part.startsWith("'") ? part.substring(1, part.length() - 1).replace("''", "'") : part;
                }
            });
        }

        var months = new StringJoiner("|");
        if (monthStyle != null) {
            for (var month : Month.values()) months.add(month.getDisplayName(monthStyle, locale));
        }
        var weekdays = new StringJoiner("|");
        if (weekdayStyle != null) {
            // System.DayOfWeek begins on Sunday.
            for (int day = 0; day < 7; day++)
                weekdays.add(DayOfWeek.SUNDAY.plus(day).getDisplayName(weekdayStyle, locale));
        }
        return String.join("\t", String.valueOf(format.getDecimalStyle().getZeroDigit()),
            months.toString(), weekdays.toString(), era, composite.toString());
    }
}