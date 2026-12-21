# syntax=docker/dockerfile:1

FROM node:26.15.1-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# Unprivileged nginx listens on 8080 and runs as a non-root user.
# Published as nginx/nginx-unprivileged; the old nginxinc/ repository stopped at 1.30.6.
FROM nginx/nginx-unprivileged:1.31.10-alpine AS runtime
# The base image can lag behind Alpine security fixes; take patched BusyBox, then drop root again.
USER root
RUN apk upgrade --no-cache busybox busybox-binsh ssl_client
USER 101
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/ledgerline/browser /usr/share/nginx/html
EXPOSE 8080
