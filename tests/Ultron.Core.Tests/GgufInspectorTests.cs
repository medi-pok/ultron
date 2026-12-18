using System.Text;
using Ultron.Inference.LlamaCpp;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class GgufInspectorTests
{
    [Fact]
    public void Inspect_ReadsHeaderAndSelectedMetadataWithoutLoadingWeights()
    {
        var path = CreateGgufFile();

        try
        {
            var result = GgufInspector.Inspect(path);

            Assert.Equal(3u, result.Version);
            Assert.Equal(42UL, result.TensorCount);
            Assert.Equal(6UL, result.MetadataCount);
            Assert.Equal("llama", result.Architecture);
            Assert.Equal("ULTRON test model", result.Name);
            Assert.Equal(4096UL, result.ContextLength);
            Assert.Equal(15UL, result.FileType);
            Assert.True(result.FileSizeBytes > 24);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Inspect_UsesArchitectureSpecificMetadataKeys()
    {
        var path = CreateGgufFile("qwen2");

        try
        {
            var result = GgufInspector.Inspect(path);

            Assert.Equal("qwen2", result.Architecture);
            Assert.Equal(32768UL, result.ContextLength);
            Assert.Equal(4096UL, result.EmbeddingLength);
            Assert.Equal(32UL, result.BlockCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Inspect_RejectsFilesWithoutGgufMagic()
    {
        var path = Path.GetTempFileName();

        try
        {
            File.WriteAllBytes(path, [0, 1, 2, 3, 4, 5, 6, 7]);

            Assert.Throws<InvalidDataException>(() => GgufInspector.Inspect(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Inspect_RejectsUnsupportedVersions()
    {
        var path = Path.GetTempFileName();

        try
        {
            using (var stream = File.Create(path))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(0x46554747u);
                writer.Write(99u);
                writer.Write(0UL);
                writer.Write(0UL);
            }

            Assert.Throws<InvalidDataException>(() => GgufInspector.Inspect(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string CreateGgufFile(string architecture = "llama")
    {
        var path = Path.Combine(Path.GetTempPath(), $"ultron-{Guid.NewGuid():N}.gguf");
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false);

        writer.Write(0x46554747u); // GGUF
        writer.Write(3u);
        writer.Write(42UL); // Tensor count
        writer.Write(6UL);  // Metadata count

        WriteString(writer, "general.architecture");
        writer.Write(8u);
        WriteString(writer, architecture);

        WriteString(writer, "general.name");
        writer.Write(8u);
        WriteString(writer, "ULTRON test model");

        WriteString(writer, $"{architecture}.context_length");
        writer.Write(4u);
        writer.Write(architecture == "qwen2" ? 32768u : 4096u);

        WriteString(writer, $"{architecture}.embedding_length");
        writer.Write(4u);
        writer.Write(4096u);

        WriteString(writer, $"{architecture}.block_count");
        writer.Write(4u);
        writer.Write(32u);

        WriteString(writer, "general.file_type");
        writer.Write(4u);
        writer.Write(15u);

        return path;
    }

    private static void WriteString(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write((ulong)bytes.Length);
        writer.Write(bytes);
    }
}
