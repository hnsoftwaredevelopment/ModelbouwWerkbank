"""Forced SSH command for a dedicated Modelbouwer device account.

Install root-owned, outside writable home directories. Authorize the public
key only with restrict,command="/usr/bin/python3 -I -S /usr/local/libexec/modelbuilder-relay.py".
The SSH user must have no other login method or writable authorization file.
"""
import os
import select
import socket
import sys


def relay(db, source, target):
    while True:
        ready, _, _ = select.select([source, db], [], [], 60)
        if not ready:
            return
        if source in ready:
            block = os.read(source, 65536)
            if not block:
                return
            db.sendall(block)
        if db in ready:
            block = db.recv(65536)
            if not block:
                return
            target.write(block)
            target.flush()


def main():
    if os.environ.get("SSH_ORIGINAL_COMMAND") != "modelbuilder":
        return 1
    # The client cannot choose a host, port or executable.
    with socket.create_connection(("127.0.0.1", 3306), timeout=8) as db:
        relay(db, sys.stdin.fileno(), sys.stdout.buffer)
    return 0


if __name__ == "__main__":
    sys.exit(main())
