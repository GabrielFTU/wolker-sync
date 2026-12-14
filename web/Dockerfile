FROM node:22-alpine AS build
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.27-alpine AS runtime
COPY web/nginx/site.conf /etc/nginx/conf.d/default.conf
COPY web/nginx/cabecalhos.conf /etc/nginx/cabecalhos.conf
COPY --from=build /web/dist /usr/share/nginx/html
EXPOSE 8080
