using AutoMapper;
using Template.Api.Models;
using Template.Model.Accounts;
using Template.Model.Entities;

namespace Template.Api.Utils;

public sealed class AutoMapping : Profile
{
    public AutoMapping()
    {
        CreateMap<User, UserViewModel>()
            .ForMember(destination => destination.Email, options => options.MapFrom(source => source.Email ?? string.Empty))
            .ForMember(destination => destination.Roles, options => options.MapFrom(source => source.Roles))
            .ReverseMap();

        CreateMap<User, UserSelectViewModel>()
            .ForMember(destination => destination.Email, options => options.MapFrom(source => source.Email ?? string.Empty))
            .ReverseMap();

        CreateMap<Role, RoleViewModel>()
            .ForMember(destination => destination.Name, options => options.MapFrom(source => source.Name ?? string.Empty))
            .ReverseMap();

        CreateMap<LoginViewModel, User>()
            .ForMember(destination => destination.UserName, options => options.MapFrom(source => source.Email))
            .ForMember(destination => destination.Roles, options => options.Ignore());
    }
}
