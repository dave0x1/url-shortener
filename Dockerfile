# ---- build stage: big SDK image, thrown away after publish ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# copy only the csproj first so the restore layer is cached
COPY src/UrlShortener.csproj src/
RUN dotnet restore src/UrlShortener.csproj

COPY src/ src/
RUN dotnet publish src/UrlShortener.csproj -c Release -o /app/publish --no-restore


# ---- runtime stage: small ASP.NET image, no SDK ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir /data
RUN chown $APP_UID /data 
ENV ConnectionStrings__Urls="Data Source=/data/Urls.db"

EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "UrlShortener.dll"]