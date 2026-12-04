namespace Anvil.Runner.Sessions;

public sealed class CheckoutFailedException(string message) : Exception(message);
