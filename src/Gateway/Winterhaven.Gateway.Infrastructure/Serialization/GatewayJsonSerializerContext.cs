using System.Text.Json;
using System.Text.Json.Serialization;
using Winterhaven.Common.DTOs.Users;

namespace Winterhaven.Gateway.Infrastructure.Serialization;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LoginUserRequestDto))]
[JsonSerializable(typeof(LoginUserResponseDto))]
[JsonSerializable(typeof(RegisterUserRequestDto))]
[JsonSerializable(typeof(RefreshTokenRequestDto))]
[JsonSerializable(typeof(RefreshTokenResponseDto))]
internal sealed partial class GatewayJsonSerializerContext : JsonSerializerContext
{
}
