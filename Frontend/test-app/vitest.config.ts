import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    environment: 'jsdom',
    setupFiles: ['src/setupTests.ts'],
    globals: false,
    include: ['src/tests/**/*.test.tsx'],
    coverage: ({
      provider: 'v8',
      reporter: ['text', 'lcov'],
      reportsDirectory: 'coverage',
      all: true,
      src: ['src'],
      statements: 75,
      branches: 65,
      functions: 75,
      lines: 75,
    } as any),
  },
});
