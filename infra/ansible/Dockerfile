FROM python:3.13-slim
RUN apt-get update && apt-get install -y --no-install-recommends openssh-client \
    && rm -rf /var/lib/apt/lists/* \
    && pip install --no-cache-dir ansible-core==2.22.1
WORKDIR /work
ENV ANSIBLE_NOCOLOR=1 ANSIBLE_HOST_KEY_CHECKING=True

