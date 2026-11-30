/// @description Represents an error that is thrown when one or more validation failures occur.
/// @param {String} message The message that describes the error.
function ValidationError(message = "One or more validation errors occurred.") : Error(message) constructor
{
    code = 400;
}
