using System.Diagnostics.CodeAnalysis;
using AutoMapper;
using Winterhaven.API.Core.Application.Requests.Users.LoginUser;
using Winterhaven.API.Core.Application.Requests.Users.RefreshToken;
using Winterhaven.API.Core.Application.Requests.Users.RegisterUser;
using Winterhaven.Common.DTOs.Users;

namespace Winterhaven.API.Presentation.Mappings.Users;

[ExcludeFromCodeCoverage]
internal sealed class UserMapper : Profile
{
    public UserMapper()
    {
        this.CreateMap<RegisterUserRequestDto, RegisterUserRequest>();
        this.CreateMap<LoginUserRequestDto, LoginUserRequest>();
        this.CreateMap<RefreshTokenRequestDto, RefreshTokenRequest>();
        this.CreateMap<LoginUserResponse, LoginUserResponseDto>();
        this.CreateMap<RefreshTokenResponse, RefreshTokenResponseDto>();
    }
}