# syntax=docker/dockerfile:1
# Native AOT で 1 つの実行ファイルにし、シェルの無い chiseled に置く
FROM mcr.microsoft.com/dotnet/sdk:11.0.101-resolute-aot@sha256:547160aa4fcc8db1102b1e06d5765411a8b17ebc889db25da513428ad74b3bb7 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Ennichi/Ennichi.csproj src/Ennichi/
RUN dotnet restore src/Ennichi -r linux-x64
COPY src/ src/
RUN dotnet publish src/Ennichi --no-restore -r linux-x64 -p:CopyOutputSymbolsToPublishDirectory=false -o /out/app \
 && mkdir /out/data
# 実行ファイルに入るパッケージのライセンス。文を同梱しないものは、下で上流のタグから取る。パッケージのバージョンを上げたら、タグも合わせる (Microsoft のものは .NET と同じ MIT)
RUN cd /root/.nuget/packages && for d in */*/; do \
      p="/out/app/licenses/${d%%/*}" && mkdir -p "$p" && cp "$d"*.nuspec "$p/" \
      && find "$d" -maxdepth 1 -type f \( -iname 'license*' -o -iname '*notice*' \) -exec cp -t "$p/" {} + || exit 1; \
    done
ADD --chmod=644 --checksum=sha256:df1ead8112405db9f2abd4714c3cb90e4615246da5bb345431ed25c198647492 https://raw.githubusercontent.com/DamianEdwards/RazorSlices/v0.12.2/LICENSE /out/app/licenses/razorslices/
ADD --chmod=644 --checksum=sha256:cba03f5387b05405e56b688376421acae396136af4b5116738dc6e5160f87ddd https://raw.githubusercontent.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/8.19.2/LICENSE.txt /out/app/licenses/microsoft.identitymodel/
ADD --chmod=644 --checksum=sha256:cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30 https://raw.githubusercontent.com/ericsink/SQLitePCL.raw/v3.0.5/LICENSE.TXT /out/app/licenses/sqlitepclraw/
ADD --chmod=644 --checksum=sha256:5a1ab2f670f86dd2f8d42e40a8459cc278ca6d5225a7e2a5fa3ea0184396a6d9 https://raw.githubusercontent.com/ericsink/SQLitePCL.raw/v3.0.5/NOTICE.TXT /out/app/licenses/sqlitepclraw/

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0.1-resolute-chiseled@sha256:35afbb04b2c3bef1648e794eec329de7124c1bc492fcfd3e600dbd704e5e8f90
WORKDIR /app
# 待ち受けは PORT で決める
ENV ASPNETCORE_HTTP_PORTS=
COPY --from=build /out/app ./
COPY --from=build --chown=1000:1000 /out/data ./data
USER 1000:1000
VOLUME ["/app/data"]
EXPOSE 8080
ENTRYPOINT ["./Ennichi"]
