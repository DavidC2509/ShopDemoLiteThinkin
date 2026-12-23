# Imagen única para los 3 servicios: docker build --build-arg PROJECT=Catalog/Catalog.Api -t shopdemo-catalog .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "src/${PROJECT}/$(basename ${PROJECT}).csproj" -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["sh", "-c", "dotnet $(ls ShopDemo.*.Api.dll)"]
