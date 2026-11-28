/// <reference lib="webworker" />
import { precacheAndRoute } from 'workbox-precaching';

declare const self: ServiceWorkerGlobalScope;

// Push handling arrives in M7.
precacheAndRoute(self.__WB_MANIFEST);
