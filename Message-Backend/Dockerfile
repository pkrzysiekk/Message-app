# syntax=docker/dockerfile:1
# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, so the package layer is cached until a project file changes.
COPY Message-Backend.sln ./
COPY Message-Backend/Message-Backend.csproj Message-Backend/
COPY Message-Backend.Application/Message-Backend.Application.csproj Message-Backend.Application/
COPY Message-Backend.Domain/Message-Backend.Domain.csproj Message-Backend.Domain/
COPY Message-Backend.Infrastructure/Message-Backend.Infrastructure.csproj Message-Backend.Infrastructure/
COPY Message-Backend.Presentation/Message-Backend.Presentation.csproj Message-Backend.Presentation/
RUN dotnet restore Message-Backend/Message-Backend.csproj

COPY . .
RUN dotnet publish Message-Backend/Message-Backend.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Plain HTTP inside the Docker network; nginx in front terminates TLS.
ENV ASPNETCORE_ENVIRONMENT=Docker \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Non-root user that ships with the .NET images.
USER $APP_UID

HEALTHCHECK --interval=15s --timeout=6s --start-period=30s --retries=5 \
    CMD ["dotnet", "Message-Backend.dll", "--healthcheck"]

ENTRYPOINT ["dotnet", "Message-Backend.dll"]
