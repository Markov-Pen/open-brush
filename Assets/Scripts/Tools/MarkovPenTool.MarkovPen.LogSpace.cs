using System;

/// <summary>
/// A class that represents a number in log space and provides
/// methods for performing arithmetic operations on numbers in log space
/// </summary>
public class LogSpace
{
    /// <summary>
    /// Construct a LogSpace object from a floating-point 
    /// number Class implementation
    /// </summary>
    /// <param name="number">The floating-point number to be converted to log space
    /// </param>
    public LogSpace(float number)
    {
        // Assert that the number is not NaN  operator overloading
        if (float.IsNaN(number))
        {
            throw new ArgumentException("Argument is not a number");
        }

        // Assert that the number is not negative
        if (number < 0.0)
        {
            throw new ArgumentException("Cannot take the logarithm of a negative number");
        }

        // Convert number to log space
        if (number == 0.0)
        {
            Value = float.NegativeInfinity;
        }
        else
        {
            Value = (float)Math.Log(number);
        }
    }

    /// <summary>
    /// Gets the Value in LogSpace
    /// </summary>
    public float Value { get; private set; }

    /// <summary>
    /// Construct a LogSpace object from another LogSpace object and assign it to a LogSpace variable
    /// </summary>
    /// <param name="other">The LogSpace object to be assigned to this</param>   
    public LogSpace(LogSpace other)
    {
        this.Value = other.Value;
    }

    /// <summary>
    /// Add two numbers in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing the number that is
    /// to be added to the number represented by this object
    /// </param>
    /// <returns>
    /// A LogSpace object containing the sum of the two numbers in log space
    /// </returns>
    public static LogSpace operator +(LogSpace number, LogSpace other)
    {
        LogSpace result = new LogSpace(0.0f);
        if (number.Value == float.NegativeInfinity || other.Value == float.NegativeInfinity)
        {
            if (number.Value == float.NegativeInfinity)
            {
                result.Value = other.Value;
            }
            else
            {
                result.Value = number.Value;
            }
        }
        else
        {
            if (number.Value > other.Value)
            {
                result.Value = number.Value + (float)Math.Log(1.0 + Math.Exp(other.Value - number.Value));
            }
            else
            {
                result.Value = other.Value + (float)Math.Log(1.0 + Math.Exp(number.Value - other.Value));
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
    public static LogSpace operator -(LogSpace number, LogSpace other)
    {
        LogSpace result = new LogSpace(0.0f);
        if (number.Value == float.NegativeInfinity && other.Value == float.NegativeInfinity)
        {
            return result;
        }

        if (number.Value == float.NegativeInfinity || other.Value > number.Value)
        {
            throw new ArgumentException("Cannot subtract a larger from a smaller number in log space");
        }

        if (other.Value == float.NegativeInfinity)
        {
            result.Value = number.Value;
        }
        else
        {
            result.Value = number.Value + (float)Math.Log(1.0 + Math.Exp(other.Value - number.Value));
        }

        return result;
    }

    /// <summary>
    /// Multiply two numbers in log space
    /// </summary>
    /// <param name="other"> The LogSpace object representing the number that is to be multiplied with the number represented
    /// by this object
    /// </param>
    /// <returns>
    /// A LogSpace object containing the product of the two numbers in log space
    /// </returns>
    public static LogSpace operator *(LogSpace number, LogSpace other)
    {
        LogSpace result = new LogSpace(0.0f);

        if (number.Value != float.NegativeInfinity && other.Value != float.NegativeInfinity)
        {
            result.Value = number.Value + other.Value;
        }

        return result;
    }

    /// <summary>
    /// Divide a number by another in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing the number
    /// that is to be divided by the number represented by this object</param>
    /// <returns>A LogSpace object containing the quotient of the two numbers
    /// in log space
    /// </returns>
    public static LogSpace operator /(LogSpace number, LogSpace other)
    {
        // Assert that the divisor is not zero
        if (other.Value == float.NegativeInfinity)
        {
            throw new DivideByZeroException("Cannot divide by zero in log space");
        }

        LogSpace result = new LogSpace(0.0f);
        result.Value = number.Value - other.Value;

        return result;
    }

    /// <summary>
    /// Check whether a number is less than another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is less than that represented
    /// by the other object, else false</returns>
    public static bool operator <(LogSpace number, LogSpace other)
    {
        return number.Value < other.Value;
    }

    /// <summary>
    /// Check whether a number is greater than another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is greater than that represented
    /// by the other object, else false</returns>
    public static bool operator >(LogSpace number, LogSpace other)
    {
        return number.Value > other.Value;
    }

    /// <summary>
    /// Check whether a number is less or equal to another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is less than or equal to that represented
    /// by the other object, else false</returns>
    public static bool operator <=(LogSpace number, LogSpace other)
    {
        return number.Value <= other.Value;
    }

    /// <summary>
    /// Check whether a number is greater or equal to another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is greater than or equal to that represented
    /// by the other object, else false</returns>
    public static bool operator >=(LogSpace number, LogSpace other)
    {
        return number.Value >= other.Value;
    }

    /// <summary>
    /// Check whether a number is equal to another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is equal to that represented
    /// by the other object, else false</returns>
    public static bool operator ==(LogSpace number, LogSpace other)
    {
        return number.Value == other.Value;
    }

    /// <summary>
    /// Check whether a number is not equal to another number in log space
    /// </summary>
    /// <param name="other">The LogSpace object representing number to be compared
    /// to the one represented by this object</param> 
    /// <returns>True if the number represented by this object is not equal to that represented
    /// by the other object, else false</returns>
    public static bool operator !=(LogSpace number, LogSpace other)
    {
        return number.Value != other.Value;
    }
}
