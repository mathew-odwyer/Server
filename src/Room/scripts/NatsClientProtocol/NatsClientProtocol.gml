/// @description Provides a NATS client-side protocol handler for a `Struct.Client`.
/// @param {Function} send The function used to send messages through the socket.
/// @param {Struct} options The NATS connection options.
function NatsClientProtocol(send, options = {}) constructor
{
	/// @type {Struct.Logger}
	/// @description The logger instance for logging protocol events.
	static _logger = new Logger(nameof(NatsClientProtocol));

	/// @type {Function}
	/// @description The function used to send messages to the NATS server.
	_send = send;

	/// @type {Struct}
	/// @description The NATS connection options (verbose, pedantic, name, version, etc.).
	_options = options;
	
	/// @type {String}
	/// @description The NATS protocol line terminator.
	_terminator = "\r\n";
	
	/// @type {Struct}
	/// @description Maps subject names to their subscriber callback functions.
	_command_to_handler_map = {};
	
	/// @description Subscribes to a subject and registers a callback to handle incoming messages.
	/// @param {String} subject The subject to subscribe to.
	/// @param {Function} callback The callback function to invoke when a message arrives on the subject. Callback receives (payload, reply_to); a returned value is sent when reply_to is provided.
	subscribe = function(subject, callback)
	{
		_logger.log(log_type.trace, $"Subscribing to: '{subject}'");
		var result = _send($"SUB {subject} {subject}{_terminator}");

		if (!result)
		{
			_logger.log(log_type.error, $"Failed to subscribe to: '{subject}'");
			return;
		}

		_command_to_handler_map[$ subject] = callback;
	}
	
	/// @description Publishes a message to the specified subject.
	/// @param {String} subject The subject to publish to.
	/// @param {Any} data The data to publish (will be JSON stringified).
	publish = function(subject, data)
	{
		_logger.log(log_type.trace, $"Publishing to: '{subject}'");

		var payload = json_stringify(data);
		var size = string_byte_length(payload);
		
		var result = _send($"PUB {subject} {size}{_terminator}{payload}{_terminator}");

		if (!result)
		{
			_logger.log(log_type.error, $"Failed to publish to: '{subject}'");
		}
	}

	/// @description Handles an incoming message from the NATS server.
	/// @param {String} payload The raw payload received from the server.
	handle_message = function(payload)
    {
		var parts = string_split(payload, _terminator, true);

		if (array_length(parts) < 1)
		{
			return;
		}

        // Find the end of the control line precisely (first occurrence of terminator).
        var controlEndPos = string_pos(_terminator, payload);
        
        if (controlEndPos == 0)
        {
            return;
        }

        // Control line is everything before the terminator.
        var control = string_copy(payload, 1, controlEndPos - 1);

        // Body starts immediately after the control-line terminator.
        var bodyStart = controlEndPos + string_length(_terminator);
        var remaining = string_length(payload) - (bodyStart - 1);
        var body = remaining > 0 ? string_copy(payload, bodyStart, remaining) : "";

        var parameters = string_split(control, " ", true);

		if (array_length(parameters) == 0)
		{
			return;
		}

		var command = string_upper(parameters[0]);

		switch (command)
		{
			case "INFO":
				_handle_info_command(parameters);
				break;

			case "PING":
				_handle_ping_command();
				break;

			case "MSG":
				_handle_msg_command(parameters, body);
				break;
		}
    }
	
	/// @description Handles an INFO command from the server.
	_handle_info_command = function(parameters)
	{
		var info = json_parse(parameters[1]);
		
		_logger.log(log_type.debug, $"Connecting to: '{info[$ "server_name"]}'...");
		
		var connect = {
			verbose: _options[$ "verbose"] ?? false,
			pedantic: _options[$ "pedantic"] ?? false,
			name: _options[$ "name"] ?? "GameMaker NATS Client",
			lang: "GML",
			version: _options[$ "version"] ?? GM_version,
		};
		
		_send($"CONNECT {json_stringify(connect)}{_terminator}");
	}
	
	/// @description Handles a PING command from the server by responding with PONG.
	_handle_ping_command = function()
	{
		_send($"PONG{_terminator}");
	}

	/// @description Handles an exception thrown while processing an incoming MSG command.
	/// @param {String} reply_to The reply subject, if the message is a request.
	/// @param {Struct} ex The exception thrown by the handler.
	_handle_msg_exception = function(reply_to, ex)
	{
		var is_client_error = is_instanceof(ex, ValidationError) ||
                              is_instanceof(ex, AuthorizationError) ||
                              is_instanceof(ex, TimeoutError);

		var error_code = int64(500);

		if (is_client_error)
		{
			error_code = int64(ex[$ "code"] ?? 500);
		}

		if (reply_to != "")
		{
			if (!is_client_error)
			{
				_logger.log(log_type.error, $"Error handling NATS message: {ex}");
			}

			var error_payload = {
				error: {
                    code: error_code,
					message: is_client_error ? ex.message : "An unexpected error occurred. Please try again later.",
				},
			};
			var serialized_payload = json_stringify(error_payload);
			var size = string_byte_length(serialized_payload);
			var result = _send($"PUB {reply_to} {size}{_terminator}{serialized_payload}{_terminator}");

			if (!result)
			{
				_logger.log(log_type.error, $"Failed to reply to NATS request on: '{reply_to}'");
			}

			return;
		}

		_logger.log(log_type.error, $"Error handling NATS message: {ex}");
		throw new NatsError($"Error handling NATS message.", ex);
	}

	/// @description Sends a handler response, waiting for promises when handling a request.
	/// @param {String} reply_to The reply subject, if the message is a request.
	/// @param {Any} response The value or promise returned by the handler.
	_handle_msg_response = function(reply_to, response)
	{
		if (reply_to == "")
		{
			return;
		}

		if (is_instanceof(response, __Promise))
		{
			response
				.next(method({reply_to, publish}, function(value)
				{
					if (!is_undefined(value))
					{
						publish(reply_to, value);
					}
				}))
				.fail(method({_handle_msg_exception, reply_to}, function(ex)
				{
					_handle_msg_exception(reply_to, ex);
				}));

			return;
		}

		if (!is_undefined(response))
		{
			publish(reply_to, response);
		}
	}

	/// @description Handles an incoming MSG command by routing to the appropriate subscriber callback.
	/// @param {Array<String>} parameters The MSG command parameters parsed from the server message.
	/// @param {String} body The message body/payload.
	_handle_msg_command = function(parameters, body)
	{
		var reply_to = "";

		try
		{
			var subject = parameters[1];
			reply_to = array_length(parameters) > 3 ? parameters[3] : "";
			var handler = _command_to_handler_map[$ subject];

			if (is_undefined(handler))
			{
				_logger.log(log_type.warning, $"No handler registered for subject: '{subject}'");
				return;
			}
			
			var response = handler(json_parse(body), reply_to);
			_handle_msg_response(reply_to, response);
		}
		catch (ex)
		{
			_handle_msg_exception(reply_to, ex);
		}
	}
}