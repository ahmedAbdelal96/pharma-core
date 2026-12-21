import { createServer, request as requestHttp } from 'node:http'
import { existsSync, readFileSync, statSync } from 'node:fs'
import { extname, resolve, sep } from 'node:path'
import process from 'node:process'
import { URL } from 'node:url'
import { spawnSync } from 'node:child_process'

const port = Number(process.env.PHARMACORE_E2E_FRONTEND_PORT ?? 5173)
const apiPort = Number(process.env.PHARMACORE_E2E_API_PORT ?? 5080)
const distRoot = resolve('dist')
const indexPath = resolve(distRoot, 'index.html')

if (!existsSync(indexPath)) {
  const build = spawnSync('npm', ['run', 'build'], { stdio: 'inherit', shell: process.platform === 'win32' })
  if (build.status !== 0) process.exit(build.status ?? 1)
}

const mimeTypes = new Map([
  ['.css', 'text/css; charset=utf-8'],
  ['.html', 'text/html; charset=utf-8'],
  ['.ico', 'image/x-icon'],
  ['.js', 'text/javascript; charset=utf-8'],
  ['.json', 'application/json; charset=utf-8'],
  ['.png', 'image/png'],
  ['.svg', 'image/svg+xml'],
  ['.woff', 'font/woff'],
  ['.woff2', 'font/woff2'],
])

const server = createServer((incoming, outgoing) => {
  const requestPath = incoming.url ?? '/'
  if (requestPath === '/api' || requestPath.startsWith('/api/') || requestPath === '/health' || requestPath.startsWith('/health?')) {
    const upstream = requestHttp({
      hostname: '127.0.0.1',
      port: apiPort,
      path: requestPath,
      method: incoming.method,
      headers: { ...incoming.headers, host: `127.0.0.1:${apiPort}` },
    }, response => {
      outgoing.writeHead(response.statusCode ?? 502, response.headers)
      response.pipe(outgoing)
    })
    upstream.on('error', error => {
      if (!outgoing.headersSent) outgoing.writeHead(502, { 'content-type': 'text/plain; charset=utf-8' })
      outgoing.end(`Local PharmaCore API proxy failed: ${error.message}`)
    })
    incoming.pipe(upstream)
    return
  }

  let decodedPath
  try {
    decodedPath = decodeURIComponent(new URL(requestPath, 'http://localhost').pathname)
  } catch {
    outgoing.writeHead(400).end()
    return
  }

  const candidate = resolve(distRoot, `.${decodedPath}`)
  if (candidate !== distRoot && !candidate.startsWith(`${distRoot}${sep}`)) {
    outgoing.writeHead(403).end()
    return
  }
  const filePath = existsSync(candidate) && statSync(candidate).isFile() ? candidate : indexPath
  outgoing.writeHead(200, { 'content-type': mimeTypes.get(extname(filePath)) ?? 'application/octet-stream' })
  outgoing.end(readFileSync(filePath))
})

server.listen(port, '127.0.0.1', () => process.stdout.write(`REAL_E2E_FRONTEND_READY=http://127.0.0.1:${port}\n`))
