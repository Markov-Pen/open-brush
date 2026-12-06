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
    public T Value { get; private set;}

    
    /// <summary>
    /// Construct a LogSpace object from another LogSpace object and assign it to a LogSpace variable
    /// </summary>
    /// <param name="other">The LogSpace object to be assigned to this</param>   
    public LogSpace(LogSpace<T> other){
        this.Value = other.Value;
    }

    /// <summary>
    /// Add two numbers in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing the number that is to be added to the number represented by this object</param>
    /// <returns>A LogSpace object containing the sum of the two numbers in log space</returns>
    public static LogSpace<T> operator +(LogSpace<T> number, LogSpace<T> other)
        {
            LogSpace<T> result = new LogSpace<T>(T.Zero);
            if (number.Value == T.NegativeInfinity || other.Value == T.NegativeInfinity) {
                if (number.Value == T.NegativeInfinity) {
                    result.Value = other.Value;
                } else {
                    result.Value = number.Value;
                }
            } else {
                if (number.Value > other.Value) {
                    result.Value = number.Value + T.LogP1(T.Exp(other.Value - number.Value));
                } else {
                    result.Value = other.Value + T.LogP1(T.Exp(number.Value - other.Value));
                }
            }
            return result;
        }
        /// <summary>
        /// Subtract a number from another in log space 
        /// </summary>      
        /// <param name="other">The LogSpace object representing the number that is 
        /// to be subtracted from the number represented by this object</param>
        /// <returns>A LogSpace object containing the difference of the two numbers in log space</returns>
        public static LogSpace<T> operator -(LogSpace<T> number, LogSpace<T> other)
        {
            LogSpace<T> result = new LogSpace<T>(T.Zero);
            if (number.Value == T.NegativeInfinity && other.Value == T.NegativeInfinity) {
                return result;
            }
            if (number.Value == T.NegativeInfinity || other.Value > number.Value) {
                throw new ArgumentException("Cannot subtract a larger from a smaller number in log space");
            }
            if (other.Value == T.NegativeInfinity) {
                result.Value = number.Value;
            } else {
                result.Value = number.Value + T.LogP1(-T.Exp(other.Value - number.Value));
            }
            return result;
}
} 