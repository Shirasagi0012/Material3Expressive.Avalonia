// Run with the same JDK as the Compose desktop reference, from the repository root:
// java scripts/ExportMediumDates.java
import java.nio.file.*;
import java.text.DateFormat;
import java.time.*;
import java.time.chrono.IsoChronology;
import java.time.format.*;
import java.util.*;
import java.util.regex.*;

class ExportMediumDates {
    public static void main(String[] args) throws Exception {
        var rows = new TreeMap<String, TreeSet<String>>();
        var tokens = Pattern.compile("'(?:[^']|'')*'|([a-zA-Z])\\1*|.");
        for (var locale : DateFormat.getAvailableLocales()) {
            if (locale.hasExtensions()) continue;
            var format = DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).localizedBy(locale);
            var pattern = DateTimeFormatterBuilder.getLocalizedDateTimePattern(
                FormatStyle.MEDIUM, null, IsoChronology.INSTANCE, locale);
            var parts = tokens.matcher(pattern);
            var composite = new StringBuilder();
            while (parts.find()) {
                var part = parts.group();
                composite.append(switch (part) {
                    case "y" -> "{0}";
                    case "M" -> "{1}";
                    case "MM" -> "{2}";
                    case "d" -> "{3}";
                    case "dd" -> "{4}";
                    case "MMM" -> "{5}";
                    default -> {
                        if (parts.group(1) != null) throw new IllegalArgumentException(pattern);
                        if (part.equals("''")) yield "'";
                        yield part.startsWith("'") ? part.substring(1, part.length() - 1).replace("''", "'") : part;
                    }
                });
            }
            var months = new StringJoiner("|");
            if (composite.indexOf("{5}") >= 0)
                for (var month : Month.values()) months.add(month.getDisplayName(TextStyle.SHORT, locale));
            var zero = format.getDecimalStyle().getZeroDigit();
            var data = zero + "\t" + months + "\t" + composite;
            rows.computeIfAbsent(data, key -> new TreeSet<>()).add(locale.toLanguageTag());
        }
        var output = new StringBuilder();
        for (var row : rows.entrySet())
            output.append(String.join(" ", row.getValue())).append('\t').append(row.getKey()).append('\n');
        Files.writeString(Path.of("src/Material3Expressive/Components/DatePicker/MediumDates.tsv"), output);
    }
}
