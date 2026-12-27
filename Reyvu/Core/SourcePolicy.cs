using System.IO;

namespace Reyvu.Core;

internal sealed record SourceConfig(string Location, string User, string Password, string EpgLocation = "")
{
    internal bool IsXtream => !string.IsNullOrEmpty(User);

    internal Task<PlaylistResult> LoadAsync(CancellationToken ct) => IsXtream
        ? Playlist.XtreamWithMetadataAsync(Location, User, Password, ct)
        : Playlist.LoadWithMetadataAsync(Location, ct);
}

internal static class SourcePolicy
{
    internal static bool MatchesAccount(SourceConfig? current, bool xtream, string location, string user) =>
        current is not null && current.IsXtream == xtream &&
        string.Equals(current.Location.Trim(), location.Trim(), StringComparison.Ordinal) &&
        (!xtream || string.Equals(current.User, user.Trim(), StringComparison.Ordinal));

    internal static string ResolveGuide(SourceConfig? current, bool sameAccount, string password, string epgLocation)
    {
        var guide = epgLocation.Trim();
        bool credentialsChanged = !sameAccount || (password.Length > 0 && password != current?.Password);
        return credentialsChanged && guide == current?.EpgLocation?.Trim() ? "" : guide;
    }

    internal static SourceConfig? Resolve(
        SourceConfig? current, bool xtream, string location, string user, string password, string epgLocation)
    {
        bool sameAccount = MatchesAccount(current, xtream, location, user);
        var resolvedUser = xtream ? user.Trim() : "";
        var resolvedPassword = xtream
            ? (password.Length != 0 ? password : sameAccount ? current!.Password : "")
            : "";
        if (xtream && (resolvedUser.Length == 0 || string.IsNullOrEmpty(resolvedPassword))) return null;

        var guide = ResolveGuide(current, sameAccount, resolvedPassword, epgLocation);
        return new SourceConfig(location.Trim(), resolvedUser, resolvedPassword, guide);
    }

    internal static void UpdateRememberedFile(string path, byte[]? protectedConfig)
    {
        if (protectedConfig is null)
        {
            File.Delete(path);
            return;
        }

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, protectedConfig);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
