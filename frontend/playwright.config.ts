import { defineConfig } from '@playwright/test'
import { readFileSync } from 'node:fs'

// The suite drops and recreates its own database, attendance_e2e. Development data in attendance_db is never touched.
const password = /^POSTGRES_PASSWORD=(.*)$/m.exec(readFileSync('../.env', 'utf8'))?.[1].trim()
if (!password) throw new Error('Thiếu POSTGRES_PASSWORD trong .env ở thư mục gốc.')

const api = 'http://localhost:5001'
const web = 'http://localhost:5174'
const project = '--project Attendance.API'

export default defineConfig({
  testDir: './e2e',
  timeout: 45_000,
  fullyParallel: false,
  workers: 1,
  reporter: 'list',
  use: {
    baseURL: web,
    channel: process.env.E2E_BROWSER ?? 'msedge',
    viewport: { width: 1440, height: 900 },
    timezoneId: 'America/New_York', // Screens must show Vietnam time whatever the browser's zone is.
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
  webServer: [
    {
      cwd: '../backend',
      command: [
        `dotnet build Attendance.API`,
        `dotnet ef database drop --force --no-build ${project}`,
        `dotnet ef database update --no-build ${project}`,
        `dotnet run --no-build --no-launch-profile ${project} -- --seed-demo`,
        `dotnet run --no-build --no-launch-profile ${project} -- --urls ${api}`,
      ].join(' && '),
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ConnectionStrings__DefaultConnection: `Host=127.0.0.1;Port=5433;Database=attendance_e2e;Username=attendance_user;Password=${password}`,
        Cors__AllowedOrigins__0: web,
      },
      url: `${api}/health`,
      timeout: 120_000,
      reuseExistingServer: false,
    },
    {
      // The production bundle, in its own folder; this also leaves a running dev server alone.
      command: 'npx vite build --outDir node_modules/.e2e-dist --emptyOutDir && npx vite preview --outDir node_modules/.e2e-dist --port 5174 --strictPort',
      env: { VITE_API_BASE_URL: `${api}/api` },
      url: web,
      reuseExistingServer: false,
    },
  ],
})
