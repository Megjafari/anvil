namespace Anvil.Runner.Sessions;

public sealed class ImageUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
