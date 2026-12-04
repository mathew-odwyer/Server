/// @description Initialize default parameters.

#macro room_identifier environment_get_variable("ROOM_ID")

instance_singleton(obj_map_loader);

/// @type {String}
/// @description The TMX map data.
map_data = undefined;

/// @type {Struct.Logger}
/// @description The logger.
_logger = new Logger(nameof(obj_map_loader));

/// @type {Struct.RoomClient}
/// @description The room client used to fetch and load the servers room data (maps, sounds, etc).
_room_client = new RoomClient({ x_api_key: api_key });

_logger.log(log_type.debug, "Loading room...");

_room_client
	.get_async({ room_id: room_identifier })
	.next(method(self, function(response)
	{
        show_debug_message(json_stringify(response, true));

		map_data = response.map_data;
		map_load_map(map_data);
		
		_logger.log(log_type.information, $"Loaded room: '{response.name}'");
	}))
	.fail(method({_logger}, function(error)
	{
		_logger.log(log_type.error, $"Failed to load room data: {error}");
		throw new Error($"Failed to load room data", error);
	}));