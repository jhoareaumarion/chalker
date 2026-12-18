# Run Chalker locally

By the end of this tutorial Chalker runs on your machine, against a local PostgreSQL and a local Keycloak, and you are signed in as an athlete.

You need the .NET SDK named in `global.json` and Docker.

## 1. Start PostgreSQL

```sh
docker run -d --name chalker-db -p 5432:5432 \
  -e POSTGRES_USER=chalker -e POSTGRES_PASSWORD=chalker -e POSTGRES_DB=chalker \
  postgres:18
```

## 2. Start Keycloak

```sh
docker run -d --name chalker-kc -p 8180:8080 \
  -e KC_BOOTSTRAP_ADMIN_USERNAME=admin -e KC_BOOTSTRAP_ADMIN_PASSWORD=admin \
  quay.io/keycloak/keycloak:26.4 start-dev
```

Open <http://localhost:8180>, sign in as `admin` / `admin`, and in the `master` realm follow [Set up the Keycloak client](../how-to/set-up-keycloak-client.md) with `http://localhost:8080` as the public URL. Then create a user (**Users → Add user**), give it a password (**Credentials**, temporary off) and add it to the organization (**Organizations → chalker → Members → Add member**); no mail server is needed for that.

## 3. Set the configuration

```sh
export Chalker__PublicUrl=http://localhost:8080
export Chalker__Auth__Authority=http://localhost:8180/realms/master
export Chalker__Auth__ClientId=chalker
export Chalker__Auth__ClientSecret=<the client secret from Keycloak>
export Chalker__Auth__GroupClaim=organization
export Chalker__Auth__RequiredGroup=chalker
export Chalker__Database__Host=localhost
export Chalker__Database__Name=chalker
export Chalker__Database__Username=chalker
export Chalker__Database__Password=chalker
export ASPNETCORE_ENVIRONMENT=Development
```

`Development` makes a missing French text throw instead of showing its key.

## 4. Create the schema and start

```sh
dotnet run --project src/Chalker.Web -- migrate
dotnet run --project src/Chalker.Web
```

Chalker listens on <http://localhost:8080>; the health endpoints are on <http://localhost:8081/healthz> and <http://localhost:8081/readyz>.

## 5. Sign in

Open <http://localhost:8080>. Keycloak asks for the user you created, then you land on the Chalker home page with your name.

Browsers accept the `Secure` session cookie on `http://localhost`, which is why this works without TLS. On any other host name Chalker must be served over HTTPS.

## Clean up

```sh
docker rm -f chalker-db chalker-kc
```
