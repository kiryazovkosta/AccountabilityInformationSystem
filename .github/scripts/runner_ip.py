#!/usr/bin/env python3
"""Prints the public IPv4 address of this runner, for the firewall of the database (AIS-099).

The answer of a website ends up in an Azure command and opens the firewall, so it is not trusted: it must be exactly
one public IPv4 address, and two independent services must agree on it.
"""
import ipaddress
import sys
import urllib.request
from collections import Counter

SOURCES = (
    "https://api.ipify.org",
    "https://checkip.amazonaws.com",
    "https://ipv4.icanhazip.com",
)


def parse(answer):
    """The address as text, or None when the answer is anything else."""
    try:
        address = ipaddress.IPv4Address(answer.strip())
    except ValueError:
        return None
    return str(address) if address.is_global else None


def agree(answers):
    """The address that at least two answers contain, or None."""
    addresses = Counter(address for address in map(parse, answers) if address)
    if not addresses:
        return None
    address, votes = addresses.most_common(1)[0]
    return address if votes >= 2 else None


def ask(url):
    for _ in range(3):
        try:
            with urllib.request.urlopen(url, timeout=10) as response:
                return response.read(100).decode("ascii", "replace")
        except OSError as error:
            print(f"{url}: {error}", file=sys.stderr)
    return ""


def main():
    address = agree(ask(url) for url in SOURCES)
    if address is None:
        print("No two services gave the same public IPv4 address; the firewall stays closed.", file=sys.stderr)
        return 1
    print(address)
    return 0


if __name__ == "__main__":
    sys.exit(main())
