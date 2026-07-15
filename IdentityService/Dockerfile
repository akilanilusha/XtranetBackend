#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443
VOLUME /tmp /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/commerce/Identity2/Identity2.csproj", "src/commerce/Identity2/"]
RUN dotnet restore "src/commerce/Identity2/Identity2.csproj"
COPY . .
WORKDIR "/src/src/commerce/Identity2"
RUN dotnet build "Identity2.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Identity2.csproj" -c Release -o /app/publish

FROM base AS final
ARG BUILD_ID=local
ARG IMAGE_TAG=local
ARG SERVICE_NAME=ccp-Identity
ARG BUILD_NUMBER=local

ENV BUILD_ID=${BUILD_ID}
ENV APP_VERSION=${IMAGE_TAG}
ENV SERVICE_NAME=${SERVICE_NAME}
ENV BUILD_NUMBER=${BUILD_NUMBER}
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Identity2.dll"]