// Run from the repository root with the JDK used by the desktop Compose reference:
// java scripts/ExportDesktopDates.java [--check]
import java.nio.file.Files;
import java.nio.file.Path;
import java.text.DateFormat;
import java.text.SimpleDateFormat;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.time.chrono.HijrahChronology;
import java.time.chrono.JapaneseChronology;
import java.time.temporal.ChronoField;
import java.time.Month;
import java.time.chrono.IsoChronology;
import java.time.chrono.IsoEra;
import java.time.format.*;
import java.util.*;
import java.util.regex.Pattern;

class ExportDesktopDates {
    private static final Path DIRECTORY = Path.of("src/Material3Expressive/Components/DatePicker");
    private static final Pattern TOKENS = Pattern.compile("'(?:[^']|'')*'|([a-zA-Z])\\1*|.");

    private static boolean check;

    public static void main(String[] args) throws Exception {
        if (args.length != 0 && !Arrays.equals(args, new String[] { "--check" }))
            throw new IllegalArgumentException("Expected no arguments or --check");
        check = args.length == 1;
        export(FormatStyle.MEDIUM, "MediumDates.tsv");
        export(FormatStyle.FULL, "FullDates.tsv");
        exportCalendars();
    }

    // PlatformDateFormat.desktop.kt uses SimpleDateFormat for LLLL yyyy and SHORT input,
    // independently of the java.time chronology used for headings and descriptions.
    private static void exportCalendars() throws Exception {
        var months = new TreeMap<String, TreeSet<String>>();
        var calendars = new TreeMap<String, TreeSet<String>>();
        for (var locale : DateFormat.getAvailableLocales()) {
            if (locale.hasExtensions()) continue;
            var tag = locale.toLanguageTag();
            var monthFormat = new SimpleDateFormat("LLLL", locale);
            monthFormat.setTimeZone(TimeZone.getTimeZone("UTC"));
            var names = new StringJoiner("|");
            for (int month = 1; month <= 12; month++) {
                names.add(monthFormat.format(Date.from(LocalDate.of(2024, month, 1)
                    .atStartOfDay(ZoneOffset.UTC).toInstant())));
            }
            var input = (SimpleDateFormat) DateFormat.getDateInstance(DateFormat.SHORT, locale);
            var inputCalendar = input.getCalendar();
            var labels = new StringJoiner("|");
            var fullNames = new StringJoiner("|");
            for (int index = 0; index < 7; index++) {
                var day = DayOfWeek.SUNDAY.plus(index);
                labels.add(day.getDisplayName(TextStyle.NARROW, locale));
                fullNames.add(day.getDisplayName(TextStyle.FULL, locale));
            }
            var row = String.join("\t", names.toString(), input.toPattern(), inputCalendar.getCalendarType(),
                Integer.toString(inputCalendar.getFirstDayOfWeek() - Calendar.SUNDAY), labels.toString(), fullNames.toString());
            months.computeIfAbsent(row, key -> new TreeSet<>()).add(tag);

            for (var calendar : List.of("japanese", "buddhist", "roc", "islamic-umalqura")) {
                var extended = new Locale.Builder().setLocale(locale).setUnicodeLocaleKeyword("ca", calendar).build();
                for (var style : List.of(FormatStyle.MEDIUM, FormatStyle.FULL)) {
                    var calendarRow = describe(extended, style);
                    // Some explicit chronologies have an empty regional pattern (fr-BE,
                    // for instance). Let locale lookup find the parent of that style.
                    if (calendarRow == null) continue;
                    var key = calendar + "\t" + style + "\t" + calendarRow;
                    calendars.computeIfAbsent(key, k -> new TreeSet<>()).add(tag);
                }
            }
        }
        writeRows(months, "DesktopMonths.tsv");
        writeRows(calendars, "CalendarDates.tsv");

        // Serialize era boundaries in the same order as the names exported by describe.
        // The JDK Japanese chronology starts on 1873-01-01 (Meiji 6).
        var japanese = JapaneseChronology.INSTANCE;
        var eras = new StringBuilder();
        for (var era : japanese.eras()) {
            var start = LocalDate.of(1873, 1, 1);
            if (!japanese.date(start).getEra().equals(era)) {
                start = LocalDate.from(japanese.date(era, 2, 1, 1)).minusYears(1);
                while (!japanese.date(start).getEra().equals(era)) start = start.plusDays(1);
            }
            var firstYear = start.getYear() - japanese.date(start).get(ChronoField.YEAR_OF_ERA) + 1;
            eras.append(start).append('\t').append(firstYear).append('\n');
        }
        publish("JapaneseEras.tsv", eras);

        // Keep exactly the public calendar's coverage, including dates beyond .NET's range.
        var hijrah = HijrahChronology.INSTANCE;
        var range = hijrah.range(ChronoField.YEAR);
        var starts = new StringBuilder();
        for (int year = (int)range.getMinimum(); year <= range.getMaximum(); year++) {
            starts.append(year);
            for (int month = 1; month <= 12; month++)
                starts.append('\t').append(hijrah.date(year, month, 1).toEpochDay());
            starts.append('\t').append(hijrah.date(year, 12, 1).lengthOfMonth()).append('\n');
        }
        publish("UmmAlQura.tsv", starts);
    }

    private static void export(FormatStyle style, String file) throws Exception {
        var rows = new TreeMap<String, TreeSet<String>>();
        for (var locale : DateFormat.getAvailableLocales()) {
            if (locale.hasExtensions()) continue;
            var row = Objects.requireNonNull(describe(locale, style), locale.toLanguageTag());
            rows.computeIfAbsent(row, key -> new TreeSet<>()).add(locale.toLanguageTag());
        }
        writeRows(rows, file);
    }

    private static void writeRows(Map<String, TreeSet<String>> rows, String file) throws Exception {
        var output = new StringBuilder();
        for (var row : rows.entrySet()) {
            output.append(String.join(" ", row.getValue())).append('\t').append(row.getKey()).append('\n');
        }
        publish(file, output);
    }

    private static void publish(String file, StringBuilder output) throws Exception {
        var path = DIRECTORY.resolve(file);
        if (!check) Files.writeString(path, output);
        else if (!Files.readString(path).replace("\r\n", "\n").contentEquals(output))
            throw new IllegalStateException("Desktop calendar table is stale: " + file);
    }

    private static String describe(Locale locale, FormatStyle style) {
        var format = DateTimeFormatter.ofLocalizedDate(style).localizedBy(locale);
        var chronology = format.getChronology();
        var pattern = DateTimeFormatterBuilder.getLocalizedDateTimePattern(style, null, chronology, locale);
        if (pattern.isBlank()) return null;
        var parts = TOKENS.matcher(pattern);
        var composite = new StringBuilder();
        TextStyle monthStyle = null, weekdayStyle = null;
        String era = "";
        while (parts.find()) {
            var part = parts.group();
            composite.append(switch (part) {
                case "y" -> "{0}";
                case "Y" -> "{8}"; // Galician FULL non-ISO patterns use a localized week-based year.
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
                case "G", "GG", "GGG", "GGGG", "GGGGG" -> {
                    var eraStyle = part.length() == 5 ? TextStyle.NARROW
                        : part.length() == 4 ? TextStyle.FULL : TextStyle.SHORT;
                    if (chronology == IsoChronology.INSTANCE) era = IsoEra.CE.getDisplayName(eraStyle, locale);
                    else {
                        var names = new StringJoiner("|");
                        for (var e : chronology.eras()) names.add(e.getDisplayName(eraStyle, locale));
                        era = names.toString();
                    }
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
            var name = new DateTimeFormatterBuilder().appendText(ChronoField.MONTH_OF_YEAR, monthStyle)
                .toFormatter(locale).withChronology(chronology);
            var date = chronology.date(LocalDate.of(2000, 1, 1)).with(ChronoField.DAY_OF_MONTH, 1);
            for (var month : Month.values()) months.add(name.format(date.with(ChronoField.MONTH_OF_YEAR, month.getValue())));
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