import { VersioningType } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { NestExpressApplication } from '@nestjs/platform-express';
import { DocumentBuilder, SwaggerModule } from '@nestjs/swagger';
import helmet from 'helmet';
import { Env } from '../../config/env.validation';
import { requestContextMiddleware } from '../context/request-context.middleware';

/**
 * Everything that must be identical in production AND in e2e tests lives here, so tests exercise the
 * real HTTP configuration (prefix, versioning, security headers, CORS) and not a lookalike.
 * Pipes, filters, guards and interceptors are registered in AppModule through DI instead.
 */
export function setupApp(app: NestExpressApplication, config: ConfigService<Env, true>): void {
  app.use(requestContextMiddleware);
  app.use(helmet());

  if (config.get('TRUST_PROXY', { infer: true })) app.set('trust proxy', 1);

  const origins = config.get('CORS_ORIGINS', { infer: true });
  app.enableCors({
    origin: origins.length > 0 ? origins : false,
    credentials: true,
    methods: ['GET', 'POST', 'PUT', 'PATCH', 'DELETE'],
    maxAge: 600,
  });

  app.useBodyParser('json', { limit: '1mb' });
  app.setGlobalPrefix('api', { exclude: ['health/live', 'health/ready'] });
  app.enableVersioning({ type: VersioningType.URI, defaultVersion: '1' });
  app.enableShutdownHooks();
}

/** Swagger UI at /docs. Disabled unless SWAGGER_ENABLED=true. */
export function setupSwagger(app: NestExpressApplication, config: ConfigService<Env, true>, title = 'API'): void {
  if (!config.get('SWAGGER_ENABLED', { infer: true })) return;
  const document = SwaggerModule.createDocument(
    app,
    new DocumentBuilder().setTitle(title).setVersion('1.0').addBearerAuth().build(),
  );
  SwaggerModule.setup('docs', app, document, { swaggerOptions: { persistAuthorization: true } });
}
