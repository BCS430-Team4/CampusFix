import { defineConfig } from 'orval';

export default defineConfig({
  campusfix: {
    input: {
      target: '../CampusFix.Server/openapi.json',
    },
    output: {
      mode: 'single',
      target: './src/lib/api/generated.ts',
      client: 'fetch',
      baseUrl: '',
    },
  },
});
