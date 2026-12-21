FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
COPY --from=build /out .
RUN dotnet TaskApp.dll install-browser --with-deps
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-10000} dotnet TaskApp.dll"]