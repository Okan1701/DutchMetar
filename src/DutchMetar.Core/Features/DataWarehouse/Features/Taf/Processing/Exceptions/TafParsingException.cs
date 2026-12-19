namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Exceptions;

public class TafParsingException : Exception
{
    public TafParsingException(string message)
        : base(message)
    {
    }
}