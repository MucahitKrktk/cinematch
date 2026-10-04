FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Baked into the bundle at build time (shown on the privacy page; the line is omitted when empty).
ARG VITE_CONTACT_EMAIL=
ENV VITE_CONTACT_EMAIL=$VITE_CONTACT_EMAIL
RUN npm run build

FROM nginx:1.27-alpine
# A template: the official image renders /etc/nginx/templates/*.template into conf.d at start (only TRUSTED_* are substituted).
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
ENV TRUSTED_PROXY_CIDR=127.0.0.1/32 NGINX_ENVSUBST_FILTER=^TRUSTED_
COPY nginx-security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY nginx-proxy-api.conf /etc/nginx/snippets/proxy-api.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
