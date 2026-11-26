FROM node:24.15.0-bookworm-slim AS node
FROM mcr.microsoft.com/dotnet/sdk:10.0.404-noble

ARG GODOT_VERSION=4.7.2
ARG GODOT_SHA512=1855960b27ee3ef5e66e5e228cced69d55637b24334a7411162687dcd077d8f9f645348cdb8eae984bec8135d49ed855a1e3a16476786b8bce60774fd8402d13

RUN apt-get update && apt-get install -y --no-install-recommends \
    ca-certificates curl git unzip ripgrep python3 procps libasound2t64 libx11-6 \
    libxcursor1 libxinerama1 libxi6 libxrandr2 libgl1 libfontconfig1 libvulkan1 \
    && rm -rf /var/lib/apt/lists/*
RUN curl -fSL --retry 3 "https://github.com/godotengine/godot-builds/releases/download/${GODOT_VERSION}-stable/Godot_v${GODOT_VERSION}-stable_mono_linux_x86_64.zip" -o /tmp/godot.zip \
    && echo "${GODOT_SHA512}  /tmp/godot.zip" | sha512sum -c - \
    && unzip -q /tmp/godot.zip -d /opt \
    && ln -s "/opt/Godot_v${GODOT_VERSION}-stable_mono_linux_x86_64/Godot_v${GODOT_VERSION}-stable_mono_linux.x86_64" /usr/local/bin/godot \
    && rm /tmp/godot.zip

COPY --from=node /usr/local/bin/node /usr/local/bin/node
COPY --from=node /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/npm
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm
COPY .devcontainer/mcp/package*.json /opt/magiczny-miecz/mcp/
RUN npm ci --prefix /opt/magiczny-miecz/mcp --omit=dev --ignore-scripts --no-audit --no-fund
ARG LOCAL_UID=1000
ARG LOCAL_GID=1000
RUN test "$LOCAL_UID" -gt 0 && test "$LOCAL_GID" -gt 0 \
    && existing_user="$(getent passwd "$LOCAL_UID" | cut -d: -f1)" \
    && if [ -n "$existing_user" ] && [ "$existing_user" != app ]; then userdel "$existing_user"; fi \
    && if ! getent group "$LOCAL_GID" >/dev/null; then groupmod -g "$LOCAL_GID" app; fi \
    && usermod -u "$LOCAL_UID" -g "$LOCAL_GID" app \
    && chown -R app:"$LOCAL_GID" /home/app

# The base image excludes documentation, including the fzf key bindings.
RUN apt-get update && apt-get install -y --no-install-recommends \
    -o Dpkg::Options::=--path-include=/usr/share/doc/fzf/examples/key-bindings.zsh \
    poppler-utils python3-pil zsh zsh-autosuggestions zsh-syntax-highlighting fzf \
    && rm -rf /var/lib/apt/lists/*

RUN usermod --shell /usr/bin/zsh app \
    && install -d -m 0700 -o app -g "$LOCAL_GID" \
       /home/app/.local /home/app/.local/state /home/app/.local/state/zsh
COPY --chown=app:${LOCAL_GID} .devcontainer/zshrc /home/app/.zshrc

ARG CODEX_CLI_VERSION=0.171.0-alpha.13
RUN npm install --global --ignore-scripts --no-audit --no-fund \
       --cache /tmp/codex-npm-cache "@openai/codex@${CODEX_CLI_VERSION}" \
    && rm -rf /tmp/codex-npm-cache

ENV CODEX_HOME=/home/app/.codex
# Docker copies this private directory and its defaults into a new volume.
RUN install -d -m 0700 -o app -g "$LOCAL_GID" "$CODEX_HOME" \
    && printf 'cli_auth_credentials_store = "file"\n' > "$CODEX_HOME/config.toml" \
    && chown "app:$LOCAL_GID" "$CODEX_HOME/config.toml" \
    && chmod 0600 "$CODEX_HOME/config.toml"

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 SHELL=/usr/bin/zsh
USER app
WORKDIR /workspace
CMD ["sleep", "infinity"]
