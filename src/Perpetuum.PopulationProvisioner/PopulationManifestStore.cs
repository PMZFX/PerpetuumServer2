using System.Text.Json;

namespace Perpetuum.PopulationProvisioner;

public sealed class PopulationManifestStore : IPopulationManifestStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _path;

    public PopulationManifestStore(string path)
    {
        _path = Path.GetFullPath(path);
    }

    public async Task<PopulationManifest> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return new PopulationManifest();
        }

        await using FileStream stream = File.OpenRead(_path);
        PopulationManifest? manifest = await JsonSerializer.DeserializeAsync<PopulationManifest>(
            stream,
            JsonOptions,
            cancellationToken);
        return manifest ?? throw new PopulationProvisioningException(
            $"Manifest '{_path}' did not contain a valid object.");
    }

    public async Task SaveAsync(PopulationManifest manifest, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string temporaryPath = _path + ".tmp";
        await using (FileStream stream = new(
                         temporaryPath,
                         FileMode.Create,
                         FileAccess.Write,
                         FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, manifest, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporaryPath, _path, true);
    }
}
