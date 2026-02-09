using CloudinaryDotNet;
using DotNetEnv;
using GeneX_Backend.Modules.SMS.Services;
using GeneX_Backend.Infrastructure.CloudinaryService;
using GeneX_Backend.Infrastructure.Data;
using GeneX_Backend.Infrastructure.Notification; // Add for NotificationHub
using GeneX_Backend.Modules.Banner.Interface;
using GeneX_Backend.Modules.Banner.Service;
using GeneX_Backend.Modules.BillingInfo.Interface;
using GeneX_Backend.Modules.BillingInfo.Service;
using GeneX_Backend.Modules.Cart.Interface;
using GeneX_Backend.Modules.Cart.Services;
using GeneX_Backend.Modules.Category.Interface;
using GeneX_Backend.Modules.Category.Services;
using GeneX_Backend.Modules.Coupon.Interface;
using GeneX_Backend.Modules.Coupon.Service;
using GeneX_Backend.Modules.Dashbaord;
using GeneX_Backend.Modules.Discount.Interface;
using GeneX_Backend.Modules.Email;
using GeneX_Backend.Modules.Notification.Service;
using GeneX_Backend.Modules.Orders.Interfaces;
using GeneX_Backend.Modules.Orders.Services;
using GeneX_Backend.Modules.Products.Interfaces;
using GeneX_Backend.Modules.Products.Services;
using GeneX_Backend.Modules.Review.Interface;
using GeneX_Backend.Modules.SMS.Interface;
using GeneX_Backend.Modules.Users.Entities;
using GeneX_Backend.Modules.Users.Interfaces;
using GeneX_Backend.Modules.Users.Services;
using GeneX_Backend.Modules.WishList.Interface;
using GeneX_Backend.Modules.WishList.Service;
using Google.Apis.Auth.AspNetCore3;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using System.Text.Json.Serialization;
using GeneX_Backend.Modules.Enquiry.Interface;
using GeneX_Backend.Modules.Enquiry.Services;


Env.Load();

var builder = WebApplication.CreateBuilder(args);

// Configuration for Cloudinary
var cloudinary = new Cloudinary(new Account(
    builder.Configuration["CLOUDINARY:CLOUDNAME"],
    builder.Configuration["CLOUDINARY:APIKEY"],
    builder.Configuration["CLOUDINARY:APISECRET"]
));
builder.Services.AddSingleton(cloudinary);

builder.Configuration.AddUserSecrets<Program>();

// CORS policy for Angular frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngularApp", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials(); // Required for SignalR with authentication
    });
});

// Add services
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter 'Bearer' [space] and then your valid token.\nExample: \"Bearer eyJhbGci...\""
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] { }
        }
    });
});

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("PostgresConnection"));
});

// Identity
builder.Services.AddIdentity<UserEntity, RoleEntity>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// Dependency injection
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ISubCategoryService, SubCategoryService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ICouponService, CouponService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IDiscountService, DiscountService>();
builder.Services.AddScoped<IBillingInfoService, BillingInfoService>();
builder.Services.AddScoped<IBannerService, BannerService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ISparrowSmsService, SparrowSmsService>();
builder.Services.AddSignalR();
builder.Services.AddScoped<IEnquiryService, EnquiryService>();

// Authentication
var jwtConfig = builder.Configuration.GetSection("JwtConfig");
builder.Services.AddScoped<IJWTService, JWTService>();
builder.Services.AddScoped<CloudinaryService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
})
.AddCookie()
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtConfig["Issuer"],
        ValidAudience = jwtConfig["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtConfig["Key"])),
        NameClaimType = "sub" // Map 'sub' to User.Identity.Name and Context.UserIdentifier
    };
    // Handle SignalR token from query string
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/notificationHub"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAngularApp");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<NotificationHub>("/notificationHub"); // Map SignalR hub

var port = Environment.GetEnvironmentVariable("PORT") ?? "5177";
app.Urls.Add($"http://*:{port}");

// Seed roles and users
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<RoleEntity>>();
    var roles = new[] { "SuperAdmin", "Admin", "Customer" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new RoleEntity { Name = role });
        }
    }
}

using (var scope = app.Services.CreateScope())
{
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<UserEntity>>();
    var users = new[]
    {
        new { Email = "sohil.shrestha@pratibuddha.com.np", UserName = "sohil.shrestha", Password = "Sohil@123", Role = "SuperAdmin" , isDeleted=false},
        new { Email = "shrawan.tamrakar@pratibuddha.com.np", UserName = "shrawan.tamrakar", Password = "Shrawan@123", Role = "SuperAdmin" , isDeleted=false},
        new { Email = "info@pratibuddha.com.np", UserName = "Info@pratibuddha", Password = "Pratibuddha@123", Role = "Admin", isDeleted=false }
    };

    foreach (var userInfo in users)
    {
        var user = await userManager.FindByEmailAsync(userInfo.Email);
        if (user == null)
        {
            user = new UserEntity
            {
                FirstName = "Admin",
                Address = "address",
                Email = userInfo.Email,
                EmailConfirmed = true,
                UserName = userInfo.UserName,
                isDeleted = userInfo.isDeleted
            };
            var result = await userManager.CreateAsync(user, userInfo.Password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, userInfo.Role);
            }
        }
    }
}

app.Run();