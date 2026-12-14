# --- 1. Сборка сайта (React) ---
FROM node:22-alpine AS web
WORKDIR /app/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# --- 2. Сборка Go-сервера ---
FROM golang:1.26-alpine AS server
WORKDIR /app/server
COPY server/go.mod server/go.sum ./
RUN go mod download
COPY server/ ./
RUN CGO_ENABLED=0 go build -trimpath -ldflags="-s -w" -o /out/lriv ./cmd/api

# --- 3. Итоговый лёгкий образ ---
FROM alpine:3.20
RUN apk add --no-cache ca-certificates tzdata && adduser -D -u 10001 app
WORKDIR /app
COPY --from=server /out/lriv /app/lriv
COPY --from=web /app/web/dist /app/web
ENV STATIC_DIR=/app/web
USER app
EXPOSE 8080
CMD ["/app/lriv"]
