namespace CourtBooking.Application.Abstractions.Emails;

public sealed class EmailDeliveryException(string message, Exception? innerException = null)
    : Exception(message, innerException);
