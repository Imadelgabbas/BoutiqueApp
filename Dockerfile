FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY BoutiqueApp/BoutiqueApp.csproj BoutiqueApp/
RUN dotnet restore BoutiqueApp/BoutiqueApp.csproj
COPY BoutiqueApp/ BoutiqueApp/
RUN dotnet publish BoutiqueApp/BoutiqueApp.csproj -c Release --no-restore -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ ./
RUN mkdir -p wwwroot/images/hero && chown app:app wwwroot/images/hero
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "BoutiqueApp.dll"]
