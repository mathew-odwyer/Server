using System;
using System.Diagnostics.CodeAnalysis;

namespace Winterhaven.Common.Exceptions;

/// <summary>
/// Represents an error returned by a message-bus request responder.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class MessageBusResponseException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MessageBusResponseException"/> class.
    /// </summary>
    public MessageBusResponseException()
        : this(500, string.Empty)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageBusResponseException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public MessageBusResponseException(string message)
        : this(500, message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageBusResponseException"/> class with a specified error message and inner exception.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The exception that caused this exception.</param>
    public MessageBusResponseException(string message, Exception innerException)
        : base(message, innerException)
    {
        this.Code = 500;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageBusResponseException"/> class.
    /// </summary>
    /// <param name="code">The responder's error code.</param>
    /// <param name="message">The responder's error message.</param>
    public MessageBusResponseException(int code, string message)
        : base(message)
    {
        this.Code = code;
    }

    /// <summary>
    /// Gets the responder's error code.
    /// </summary>
    public int Code { get; }
}
