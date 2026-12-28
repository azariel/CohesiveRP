import { defineConfig, type Plugin } from 'vite';
import plugin from '@vitejs/plugin-react';

// The backend writes images into public/ while Vite watches it. On Windows, watching a file that is still
// being written fails with EBUSY, and an unhandled watcher error stops the dev server.
function tolerateLockedFiles(): Plugin {
    return {
        name: 'tolerate-locked-files',
        configureServer(server) {
            server.watcher.on('error', (error) => {
                server.config.logger.warn(`File watcher: ${error instanceof Error ? error.message : String(error)}`);
            });
        },
    };
}

// https://vitejs.dev/config/
export default defineConfig({
    plugins: [plugin(), tolerateLockedFiles()],
    server: {
        port: 11681,
    }
})
