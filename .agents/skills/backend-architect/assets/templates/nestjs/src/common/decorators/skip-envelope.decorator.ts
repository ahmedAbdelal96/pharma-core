import { SetMetadata } from '@nestjs/common';
import { SKIP_ENVELOPE_KEY } from '../constants/metadata-keys';

/** Return the handler result as-is (file downloads, health checks, webhooks that need a raw body). */
export const SkipEnvelope = () => SetMetadata(SKIP_ENVELOPE_KEY, true);
