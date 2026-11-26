FROM ubuntu:24.04

RUN apt-get update && apt-get install -y --no-install-recommends \
    poppler-utils python3 python3-pil tesseract-ocr \
    && rm -rf /var/lib/apt/lists/*

ADD --checksum=sha256:e80cc4cefbdface06e9223f43f089556b9dcf104020fbc0a200f6863c57d4405 \
    https://raw.githubusercontent.com/tesseract-ocr/tessdata_best/9ddc24e750eec0994223a9edc3fcb434a2244f3b/pol.traineddata \
    /opt/tessdata/pol.traineddata
RUN chmod 0644 /opt/tessdata/pol.traineddata && install -d -m 1777 /run/ocr

ENV TESSDATA_PREFIX=/opt/tessdata \
    OMP_THREAD_LIMIT=1 \
    PYTHONDONTWRITEBYTECODE=1
WORKDIR /workspace
CMD ["python3", "-m", "tools.ocr_service"]
