FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Paperwhite.TestServer.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish --configuration Release --no-restore --output /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute
RUN apt-get update && apt-get install -y --no-install-recommends \
    curl libfontconfig1 fonts-dejavu-core libgl1 tzdata \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/ ./
RUN install -d -o app -g app /var/log/paperwhite \
    && install -o app -g app -m 0644 /dev/null /var/log/paperwhite/access.log \
    && ln -s /var/log/paperwhite/access.log /app/access.log
USER app
EXPOSE 8765
HEALTHCHECK --interval=1m --timeout=5s --start-period=15s \
    CMD ["curl", "--fail", "--silent", "--show-error", "--output", "/dev/null", "http://127.0.0.1:8765/health"]
ENTRYPOINT ["dotnet", "Paperwhite.TestServer.dll", "0.0.0.0"]
