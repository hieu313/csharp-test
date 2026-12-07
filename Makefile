# Chạy project theo 2 cách:
#   1. Docker compose: DB + API đều chạy trong container      -> make up
#   2. Local: DB chạy trong docker, API chạy bằng dotnet run   -> make local
# Gõ `make` hoặc `make help` để xem danh sách lệnh.

SHELL   := $(shell command -v bash)
COMPOSE := docker compose

ORDER_PROJ := OrderManagementAPI
USER_PROJ  := UserManagementAPI
JOB_PROJ   := JobService

# Cổng DB map ra máy host (khớp docker-compose.data.yml)
ORDER_DB_PORT := 1434
USER_DB_PORT  := 1435

# Nạp .env vào shell của recipe (giữ đúng giá trị có dấu ngoặc kép, như docker compose đọc)
LOAD_ENV := set -a && . ./.env && set +a

.DEFAULT_GOAL := help

.PHONY: help env \
        up down reset logs ps \
        db-up db-down \
        secrets build run run-order run-user run-job local

help: ## Liệt kê các lệnh
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) \
		| awk 'BEGIN {FS = ":.*?## "}; {printf "  \033[36m%-11s\033[0m %s\n", $$1, $$2}'

env: ## Tạo .env từ .env.example nếu chưa có
	@test -f .env || { cp .env.example .env && echo "Đã tạo .env, nhớ sửa MSSQL_SA_PASSWORD"; }

# ---------- 1. Docker compose (DB + API trong container) ----------

up: env ## Build image và chạy toàn bộ (order :8081, user :8082, job :8083/hangfire)
	$(COMPOSE) up -d --build

down: ## Dừng container (giữ data)
	$(COMPOSE) down

reset: env ## Xoá volume DB, chạy lại schema + seed từ đầu
	$(COMPOSE) down -v
	$(COMPOSE) up -d --build

logs: ## Xem log, vd: make logs s=order_management_api
	$(COMPOSE) logs -f $(s)

ps: ## Trạng thái container
	$(COMPOSE) ps -a

# ---------- 2. Local (DB trong docker, API chạy bằng dotnet) ----------

db-up: env ## Chỉ chạy RabbitMQ + 2 DB + init schema/seed, chờ init xong
	$(COMPOSE) up -d --wait rabbitmq
	$(COMPOSE) up -d order_management_db_init user_management_db_init job_db_init
	@# init là container chạy 1 lần: docker wait chờ nó thoát rồi kiểm tra exit code
	@codes=$$(docker wait order_management_db_init user_management_db_init job_db_init); \
	if [ "$$(echo $$codes | tr -d ' 0')" != "" ]; then \
		echo "DB init lỗi (exit: $$codes), xem: make logs s=order_management_db_init"; exit 1; \
	fi; echo "DB sẵn sàng (order :$(ORDER_DB_PORT), user :$(USER_DB_PORT))"

db-down: ## Dừng RabbitMQ + 2 DB
	$(COMPOSE) stop rabbitmq order_management_db user_management_db

secrets: env ## Ghi connection string DB + RabbitMQ (lấy từ .env) vào user-secrets của 3 project
	@$(LOAD_ENV) && \
	dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
		"Server=localhost,$(ORDER_DB_PORT);Database=$${ORDER_DB_NAME};User Id=sa;Password=$${MSSQL_SA_PASSWORD};TrustServerCertificate=True;" \
		--project $(ORDER_PROJ) >/dev/null && \
	dotnet user-secrets set "Service:RabbitMq" \
		"amqp://$${RABBITMQ_DEFAULT_USER}:$${RABBITMQ_DEFAULT_PASS}@localhost:5672" \
		--project $(ORDER_PROJ) >/dev/null && \
	dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
		"Server=localhost,$(USER_DB_PORT);Database=$${USER_DB_NAME};User Id=sa;Password=$${MSSQL_SA_PASSWORD};TrustServerCertificate=True;" \
		--project $(USER_PROJ) >/dev/null && \
	dotnet user-secrets set "Service:RabbitMq" \
		"amqp://$${RABBITMQ_DEFAULT_USER}:$${RABBITMQ_DEFAULT_PASS}@localhost:5672" \
		--project $(USER_PROJ) >/dev/null && \
	dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
		"Server=localhost,$(ORDER_DB_PORT);Database=$${JOB_DB_NAME:-JobManagement};User Id=sa;Password=$${MSSQL_SA_PASSWORD};TrustServerCertificate=True;" \
		--project $(JOB_PROJ) >/dev/null && \
	dotnet user-secrets set "Service:RabbitMq" \
		"amqp://$${RABBITMQ_DEFAULT_USER}:$${RABBITMQ_DEFAULT_PASS}@localhost:5672" \
		--project $(JOB_PROJ) >/dev/null && \
	echo "Đã cập nhật user-secrets cho $(ORDER_PROJ), $(USER_PROJ) và $(JOB_PROJ)"

build: ## dotnet build cả 3 project
	dotnet build $(ORDER_PROJ)
	dotnet build $(USER_PROJ)
	dotnet build $(JOB_PROJ)

run-order: ## Chạy Order API (http://localhost:5077)
	dotnet run --project $(ORDER_PROJ) --launch-profile http

run-user: ## Chạy User API (http://localhost:5084)
	dotnet run --project $(USER_PROJ) --launch-profile http

run-job: ## Chạy Job service (http://localhost:5090/hangfire)
	dotnet run --project $(JOB_PROJ) --launch-profile http

run: ## Chạy cả 3 service song song, Ctrl+C dừng cả 3
	@trap 'kill 0' INT TERM EXIT; \
	dotnet run --project $(USER_PROJ) --launch-profile http & \
	dotnet run --project $(ORDER_PROJ) --launch-profile http & \
	dotnet run --project $(JOB_PROJ) --launch-profile http & \
	wait

local: db-up secrets run ## db-up + secrets + run: chạy local từ đầu tới cuối
