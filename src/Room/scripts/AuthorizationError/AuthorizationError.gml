/// @description Represents an error that is thrown when a request is made without proper authentication or when authentication fails.
/// @param {String} message The message that describes the error.
function AuthorizationError(message = "Authentication is required to perform the request.") : Error(message) constructor
{
    code = 401;
}
