using System.Numerics;

public class LogSpace<T> where T : IFloatingPointIeee754<T>
{
    /// <summary>
    /// Construct a LogSpace object from a floating-point 
    /// number Class implementation
    /// </summary>
    /// <param name="number">The floating-point number to be converted to log space
    /// </param>
    public LogSpace(T number)
    {
        // Assert that the number is not NaN  operator overloading
        if (T.IsNaN(number))
        {
            throw new ArgumentException("Argument is not a number");
        // Assert that the number is not negative
        }
        if (number < T.Zero)
        {
            throw new ArgumentException("Cannot take the logarithm of a negative number");
        }
        // Convert number to log space
        if (number == T.Zero)
        {
            Value = T.NegativeInfinity;
        }
        else
        {
            Value = T.Log(number);
        }
    }
/// <summary>
/// Gets the Value in LogSpace
/// </summary>
    public T Value { get; }

}