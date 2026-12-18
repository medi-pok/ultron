using System.Text;

namespace Ultron.Inference.LlamaCpp;

/// <summary>
/// Reads GGUF container metadata without loading tensor weights into memory.
/// This is an inspection facility only; inference still requires a compatible local runtime.
/// </summary>
public sealed record GgufModelMetadata(
    string FilePath,
    long FileSizeBytes,
    uint Version,
    ulong TensorCount,
    ulong MetadataCount,
    string? Architecture,
    string? Name,
    ulong? ContextLength,
    ulong? EmbeddingLength,
    ulong? BlockCount,
    ulong? FileType,
    string? TokenizerModel,
    ulong? QuantizationVersion,
    IReadOnlyDictionary<string, object?> Values);

/// <summary>
/// Bounded GGUF v2/v3 metadata reader. It never reads tensor payloads or allocates
/// memory proportional to model weights.
/// </summary>
public static class GgufInspector
{
    private const uint Magic = 0x46554747; // ASCII "GGUF" in little-endian.
    private const ulong MaximumMetadataEntries = 100_000;
    private const ulong MaximumArrayElements = 1_000_000;
    private const ulong MaximumStringBytes = 16 * 1024 * 1024;
    private const ulong MaximumKeyBytes = 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static GgufModelMetadata Inspect(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fullPath = Path.GetFullPath(filePath);
        var info = new FileInfo(fullPath);
        if (!info.Exists)
            throw new FileNotFoundException("GGUF model file was not found.", fullPath);

        using var stream = new FileStream(
            fullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 64 * 1024, FileOptions.SequentialScan);
        using var reader = new BinaryReader(stream, StrictUtf8, leaveOpen: true);

        try
        {
            if (stream.Length < 24 || reader.ReadUInt32() != Magic)
                throw new InvalidDataException("The file does not contain a valid GGUF header.");

            var version = reader.ReadUInt32();
            if (version is not (2 or 3))
                throw new InvalidDataException($"Unsupported GGUF version: {version}.");

            var tensorCount = reader.ReadUInt64();
            var metadataCount = reader.ReadUInt64();
            if (metadataCount > MaximumMetadataEntries)
                throw new InvalidDataException("GGUF metadata entry count exceeds the safety limit.");

            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            for (ulong index = 0; index < metadataCount; index++)
            {
                var key = ReadString(reader, MaximumKeyBytes);
                if (string.IsNullOrWhiteSpace(key))
                    throw new InvalidDataException("GGUF metadata contains an empty key.");

                var type = reader.ReadUInt32();
                var value = ReadValue(reader, type, depth: 0);
                if (!values.TryAdd(key, value))
                    throw new InvalidDataException($"GGUF metadata contains a duplicate key: {key}.");
            }

            var architecture = GetString(values, "general.architecture");
            var architecturePrefix = string.IsNullOrWhiteSpace(architecture)
                ? null
                : architecture + ".";

            return new GgufModelMetadata(
                fullPath,
                stream.Length,
                version,
                tensorCount,
                metadataCount,
                architecture,
                GetString(values, "general.name"),
                GetUInt64(values, architecturePrefix is null ? string.Empty : architecturePrefix + "context_length"),
                GetUInt64(values, architecturePrefix is null ? string.Empty : architecturePrefix + "embedding_length"),
                GetUInt64(values, architecturePrefix is null ? string.Empty : architecturePrefix + "block_count"),
                GetUInt64(values, "general.file_type"),
                GetString(values, "tokenizer.ggml.model"),
                GetUInt64(values, "general.quantization_version"),
                values);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("GGUF metadata ended unexpectedly; the file may be truncated.", exception);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("GGUF metadata contains invalid UTF-8.", exception);
        }
    }

    private static object? ReadValue(BinaryReader reader, uint type, int depth)
    {
        if (depth > 4)
            throw new InvalidDataException("GGUF metadata array nesting exceeds the safety limit.");

        return type switch
        {
            0 => reader.ReadByte(),
            1 => reader.ReadSByte(),
            2 => reader.ReadUInt16(),
            3 => reader.ReadInt16(),
            4 => reader.ReadUInt32(),
            5 => reader.ReadInt32(),
            6 => reader.ReadSingle(),
            7 => reader.ReadByte() != 0,
            8 => ReadString(reader, MaximumStringBytes),
            9 => ReadArray(reader, depth + 1),
            10 => reader.ReadUInt64(),
            11 => reader.ReadInt64(),
            12 => reader.ReadDouble(),
            _ => throw new InvalidDataException($"Unknown GGUF metadata value type: {type}.")
        };
    }

    private static object? ReadArray(BinaryReader reader, int depth)
    {
        var elementType = reader.ReadUInt32();
        var count = reader.ReadUInt64();
        if (count > MaximumArrayElements)
            throw new InvalidDataException("GGUF metadata array exceeds the safety limit.");

        // Keep array metadata compact: retain a bounded summary rather than
        // materialising potentially huge tokenizer/token arrays in memory.
        object? firstValue = null;
        for (ulong index = 0; index < count; index++)
        {
            var value = ReadValue(reader, elementType, depth);
            if (index == 0)
                firstValue = value;
        }

        return new GgufArraySummary(elementType, count, firstValue);
    }

    private static string ReadString(BinaryReader reader, ulong maximumBytes)
    {
        var length = reader.ReadUInt64();
        if (length > maximumBytes || length > (ulong)(reader.BaseStream.Length - reader.BaseStream.Position))
            throw new InvalidDataException("GGUF string length is invalid or exceeds the safety limit.");

        var bytes = reader.ReadBytes(checked((int)length));
        if ((ulong)bytes.Length != length)
            throw new EndOfStreamException();

        return StrictUtf8.GetString(bytes);
    }

    private static string? GetString(IReadOnlyDictionary<string, object?> values, string key) =>
        values.TryGetValue(key, out var value) ? value as string : null;

    private static ulong? GetUInt64(IReadOnlyDictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var value) || value is null)
            return null;

        return value switch
        {
            byte number => number,
            ushort number => number,
            uint number => number,
            ulong number => number,
            sbyte number when number >= 0 => (ulong)number,
            short number when number >= 0 => (ulong)number,
            int number when number >= 0 => (ulong)number,
            long number when number >= 0 => (ulong)number,
            _ => null
        };
    }

    public sealed record GgufArraySummary(uint ElementType, ulong Count, object? FirstValue);
}
