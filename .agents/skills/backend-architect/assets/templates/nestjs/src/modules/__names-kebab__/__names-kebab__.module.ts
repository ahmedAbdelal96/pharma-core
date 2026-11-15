import { Module } from '@nestjs/common';
import { __Names__Controller } from './__names-kebab__.controller';
import { __Names__Repository } from './__names-kebab__.repository';
import { __Names__Service } from './__names-kebab__.service';

/**
 * Public API of this module = the service only. Other modules import __Names__Module and inject
 * __Names__Service; they never touch this module's repository or entity (keeps boundaries clean and
 * lets the module be extracted into its own service later).
 */
@Module({
  controllers: [__Names__Controller],
  providers: [__Names__Service, __Names__Repository],
  exports: [__Names__Service],
})
export class __Names__Module {}
