namespace MyMSD.Infrastructure;

internal static class ExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;

    /// <summary>Not set up, or the settings could not be read.</summary>
    public const int Config = 2;

    /// <summary>This device needs verifying and the run was not interactive.</summary>
    public const int VerificationRequired = 3;

    /// <summary>Network failure, timeout, or an unexpected response from MyMSD.</summary>
    public const int ServiceError = 4;

    /// <summary>Login or verification code rejected.</summary>
    public const int AuthFailed = 5;

    public const int Usage = 64;
    public const int Cancelled = 130;
}

internal class MyMsdException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Settings are missing, unreadable or invalid.</summary>
internal sealed class ConfigException(string message, Exception? inner = null) : MyMsdException(message, inner);

/// <summary>Login rejected, or too many wrong verification codes.</summary>
internal sealed class MyMsdAuthException(string message) : MyMsdException(message);

/// <summary>Anything else the service did that we did not expect.</summary>
internal sealed class MyMsdApiException(string message, Exception? inner = null) : MyMsdException(message, inner);

/// <summary>MyMSD answered 403: the saved "verified device" cookie is missing, expired or revoked.</summary>
internal sealed class DeviceNotVerifiedException()
    : MyMsdException("This device needs to be verified again. Run MyMSD in a terminal (or `MyMSD --setup`) to verify it.");

internal sealed class UserCancelledException(string message) : MyMsdException(message);