/// @description Provides a Room API client.
/// @param {Struct} options The client options.
function RoomClient(options) constructor
{
    /// @type {String}
    /// @description The GET url.
    static _get_url = $"{api_url}/api/Room/Get";

    /// @type {Struct}
    /// @description The client options.
    _options = options;

    /// @description Gets the room.
    /// @returns {Struct.__Promise} Returns a promise that is resolved when the API responds.
    get_async = function(dto)
    {
        return http_async(_get_url, "GET", dto, _options);
    }
}