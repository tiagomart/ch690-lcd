namespace Ch690.Usb;

public sealed class DisplayInUseException() : IOException("The display is being used by another program.");
