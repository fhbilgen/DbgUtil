using System.Text;

const string Marker = "        Child SP               IP Call Site";
const int CharactersToRemove = 34;

if (args.Length == 0)
{
    Console.WriteLine("Usage: lintdiagnotes <file-name>");
    return 1;
}

try
{
    var (encoding, content) = ReadFile(args[0]);
    var (updatedContent, changedLineCount, sectionCount) = ProcessContent(content);
    ReplaceFileAtomically(args[0], updatedContent, encoding);
    Console.WriteLine($"Processed {changedLineCount} line(s) in {sectionCount} section(s).");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}

static (Encoding Encoding, string Content) ReadFile(string fileName)
{
    using var reader = new StreamReader(fileName, detectEncodingFromByteOrderMarks: true);
    var content = reader.ReadToEnd();
    return (reader.CurrentEncoding, content);
}

static (string Content, int ChangedLineCount, int SectionCount) ProcessContent(string content)
{
    var result = new StringBuilder(content.Length);
    var inStack = false;
    var sectionCount = 0;
    var changedLineCount = 0;
    var lineNumber = 1;
    var offset = 0;

    while (offset < content.Length)
    {
        var lineEnd = offset;
        while (lineEnd < content.Length && content[lineEnd] != '\r' && content[lineEnd] != '\n')
        {
            lineEnd++;
        }

        var line = content.AsSpan(offset, lineEnd - offset);
        if (inStack && line.Length != 0)
        {
            if (line.Length < CharactersToRemove)
            {
                throw new InvalidDataException(
                    $"Line {lineNumber} has only {line.Length} character(s); cannot remove {CharactersToRemove}.");
            }

            result.Append(line[CharactersToRemove..]);
            changedLineCount++;
        }
        else
        {
            if (inStack && line.Length == 0)
            {
                inStack = false;
            }

            result.Append(line);
        }

        if (!inStack && line.Equals(Marker.AsSpan(), StringComparison.Ordinal))
        {
            inStack = true;
            sectionCount++;
        }

        var separatorLength = 0;
        if (lineEnd < content.Length)
        {
            separatorLength = content[lineEnd] == '\r'
                && lineEnd + 1 < content.Length
                && content[lineEnd + 1] == '\n'
                ? 2
                : 1;
            result.Append(content.AsSpan(lineEnd, separatorLength));
        }

        offset = lineEnd + separatorLength;
        lineNumber++;
    }

    if (sectionCount == 0)
    {
        throw new InvalidDataException($"The marker was not found: {Marker}");
    }

    return (result.ToString(), changedLineCount, sectionCount);
}

static void ReplaceFileAtomically(string fileName, string content, Encoding encoding)
{
    var fullPath = Path.GetFullPath(fileName);
    var directory = Path.GetDirectoryName(fullPath)
        ?? throw new InvalidOperationException($"Could not determine the directory for '{fileName}'.");
    var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

    try
    {
        using (var stream = new FileStream(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            FileOptions.WriteThrough))
        using (var writer = new StreamWriter(stream, encoding))
        {
            writer.Write(content);
        }

        File.Replace(temporaryPath, fullPath, destinationBackupFileName: null);
    }
    finally
    {
        if (File.Exists(temporaryPath))
        {
            File.Delete(temporaryPath);
        }
    }
}
