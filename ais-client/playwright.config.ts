import { defineConfig, devices } from '@playwright/test';

const api = '../ais-server/AccountabilityInformationSystem/AccountabilityInformationSystem.Api';
const { E2E_CERTIFICATES, E2E_DATABASE_PASSWORD, E2E_ADMIN_PASSWORD, E2E_JWT_KEY, E2E_STORAGE, CI } = process.env;

/** Browser tests against the real API (AIS-083). Start them with "npm run e2e", see e2e/run.mjs. */
export default defineConfig({
  testDir: 'e2e',
  outputDir: 'e2e/.results',
  forbidOnly: !!CI,
  retries: CI ? 1 : 0,
  timeout: 45_000,
  expect: { timeout: 10_000 },
  reporter: CI ? [['github'], ['list']] : 'list',
  use: {
    baseURL: 'https://localhost:4200',
    // The certificate is made for the run.
    ignoreHTTPSErrors: true,
    actionTimeout: 10_000,
    navigationTimeout: 15_000,
    screenshot: 'only-on-failure',
    trace: CI ? 'on-first-retry' : 'off',
  },
  projects: [
    { name: 'chromium', use: devices['Desktop Chrome'] },
    // Safari: the engine of every browser on an iPhone.
    { name: 'webkit', use: devices['iPhone 15'] },
  ],
  webServer: [
    {
      name: 'api',
      command: `dotnet run --project ${api} --no-launch-profile --configuration Release`,
      url: 'https://localhost:4001/alive',
      ignoreHTTPSErrors: true,
      timeout: 300_000,
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: 'https://localhost:4001',
        Kestrel__Certificates__Default__Path: `${E2E_CERTIFICATES}/cert.pem`,
        Kestrel__Certificates__Default__KeyPath: `${E2E_CERTIFICATES}/key.pem`,
        ConnectionStrings__AccountabilityInformationSystemDb:
          `Server=127.0.0.1,14333;Database=AisE2E;User Id=sa;Password=${E2E_DATABASE_PASSWORD};TrustServerCertificate=true`,
        ConnectionStrings__blobs: E2E_STORAGE ?? '',
        SSL_CERT_FILE: `${E2E_CERTIFICATES}/cert.pem`,
        Jwt__Key: E2E_JWT_KEY ?? '',
        Seeding__AdminPassword: E2E_ADMIN_PASSWORD ?? '',
        Seeding__StartupWaitSeconds: '120',
        Smtp__Port: '11025',
        // Every test comes from the same address.
        AuthProtection__CredentialPermitLimit: '10000',
        AuthProtection__EmailPermitLimit: '10000',
        Logging__LogLevel__Default: 'Warning',
        Logging__LogLevel__Microsoft: 'Warning',
        'Logging__LogLevel__Microsoft.AspNetCore.Authentication': 'Warning',
        'Logging__LogLevel__Microsoft.IdentityModel': 'Warning',
      },
    },
    { name: 'client', command: 'node e2e/serve.mjs', url: 'https://localhost:4200', ignoreHTTPSErrors: true },
  ],
});
