#     Yukimushi Cold Chain Monitoring System

<img width="2250" height="692" alt="BannerLong" src="https://github.com/user-attachments/assets/22113537-8223-4c00-8dcf-777378034c5b" />

# setup

## Requirements

- .NET
- mosquitto
- SQLserver

### Cloning

```bash
# clone the repository
git clone https://github.com/faridfaharaj/Yukimushi-Cold-Chain-Monitoring-System.git

# cd into the project directory
cd Yukimushi-Cold-Chain-Monitoring-System
```

### Enviroment variables

#### Linux

```bash
# change theese to your actual paths
export ASPNETCORE_URLS="http://127.0.0.1:5001, https://127.0.0.1:5000"
export ConnectionStrings__DefaultConnection="DataSource=yukimushi.db;Cache=Shared"
export Mqtt__Host="http://127.0.0.1:8883"
export Mqtt__Port="1833"
export Mqtt__ClientId="Yukimushi-CCMS-App"

# if aplicable:
export Mqtt__Username="username"
export Mqtt__Password="password"

export Mqtt__UseTls="true"

export Mqtt__CaCertPath="certs/ca.crt"
export Mqtt__ClientCertPath="certs/dotnet.crt"
export Mqtt__ClientKeyPath="certs/dotnet.key"

```

#### Windows

```bash
# change theese to your actual paths
$env:ASPNETCORE_URLS = "http://127.0.0.1:5001, https://127.0.0.1:5000"
$env:ConnectionStrings__DefaultConnection = "DataSource=yukimushi.db;Cache=Shared"
$env:Mqtt__Host = "http://127.0.0.1:8883"
$env:Mqtt__Port = "1833"
$env:Mqtt__ClientId = "Yukimushi-CCMS-App"

# if applicable:
$env:Mqtt__Username = "username"
$env:Mqtt__Password = "password"

$env:Mqtt__UseTls = "true"

$env:Mqtt__CaCertPath = "certs/ca.crt"
$env:Mqtt__ClientCertPath = "certs/dotnet.crt"
$env:Mqtt__ClientKeyPath = "certs/dotnet.key"
```

### Running

```bash
dotnet build
dotnet run --project src/Api/Api.csproj

```
